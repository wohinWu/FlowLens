using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace GamifyHumanAI.Net
{
    /// <summary>
    /// 最小可用：输入 URL -> 调 /start-session -> 订阅 /ws 打印消息。
    /// </summary>
    public class ChatGptBridgeClient : MonoBehaviour
    {
        [Header("Backend")]
        [SerializeField] private string _httpBaseUrl = "http://127.0.0.1:8000";
        [SerializeField] private string _wsUrl = "ws://127.0.0.1:8000/ws";

        [Header("UI")]
        [SerializeField] private TMP_InputField _urlInput;
        [SerializeField] private InputField _legacyUrlInput;
        [SerializeField] private Button _startButton;
        [SerializeField] private TMP_Text _logText;
        [SerializeField] private Text _legacyLogText;

        private readonly ConcurrentQueue<string> _logQueue = new ConcurrentQueue<string>();
        private readonly StringBuilder _logBuffer = new StringBuilder(4096);

        private ClientWebSocket _ws;
        private CancellationTokenSource _wsCts;
        private Task _receiveTask;

        private const int MaxLogLength = 8000;

        private void Awake()
        {
            if (_startButton != null)
                _startButton.onClick.AddListener(OnClickStart);
        }

        private void OnDestroy()
        {
            if (_startButton != null)
                _startButton.onClick.RemoveListener(OnClickStart);
            _ = CloseWebSocketAsync();
        }

        private void Update()
        {
            FlushLogsToUi();
        }

        public void OnClickStart()
        {
            StartCoroutine(StartSessionFlow());
        }

        private IEnumerator StartSessionFlow()
        {
            if (_startButton != null)
                _startButton.interactable = false;

            string url = _urlInput != null && !string.IsNullOrWhiteSpace(_urlInput.text)
                ? _urlInput.text.Trim()
                : (_legacyUrlInput != null && !string.IsNullOrWhiteSpace(_legacyUrlInput.text)
                    ? _legacyUrlInput.text.Trim()
                    : "https://chatgpt.com/");

            string endpoint = _httpBaseUrl.TrimEnd('/') + "/start-session";
            string payload = JsonConvert.SerializeObject(new StartSessionPayload { url = url });
            byte[] bodyRaw = Encoding.UTF8.GetBytes(payload);

            using (var req = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Accept", "application/json");
                req.timeout = 20;

                AppendLog($"POST {endpoint} -> {url}");
                yield return req.SendWebRequest();

                bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300;
                string resp = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                if (!ok)
                {
                    AppendLog($"Start session failed: code={req.responseCode}, err={req.error}, body={resp}");
                    if (_startButton != null)
                        _startButton.interactable = true;
                    yield break;
                }

                AppendLog($"Start session ok: {resp}");
            }

            _ = EnsureWebSocketConnectedAsync();

            if (_startButton != null)
                _startButton.interactable = true;
        }

        private async Task EnsureWebSocketConnectedAsync()
        {
            if (_ws != null && _ws.State == WebSocketState.Open)
            {
                AppendLog("WebSocket already connected.");
                return;
            }

            await CloseWebSocketAsync();

            _ws = new ClientWebSocket();
            _wsCts = new CancellationTokenSource();

            try
            {
                await _ws.ConnectAsync(new Uri(_wsUrl), _wsCts.Token);
                AppendLog("WebSocket connected.");
                _receiveTask = Task.Run(() => ReceiveLoopAsync(_ws, _wsCts.Token));
            }
            catch (Exception ex)
            {
                AppendLog("WebSocket connect failed: " + ex.Message);
            }
        }

        private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken token)
        {
            byte[] buffer = new byte[4096];
            var textBuffer = new StringBuilder(4096);

            try
            {
                while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    WebSocketReceiveResult result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        AppendLog("WebSocket closed by server.");
                        return;
                    }

                    textBuffer.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    if (!result.EndOfMessage)
                        continue;

                    string json = textBuffer.ToString();
                    textBuffer.Clear();
                    HandleIncomingMessage(json);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                AppendLog("WebSocket receive error: " + ex.Message);
            }
        }

        private void HandleIncomingMessage(string json)
        {
            WsMessage msg = null;
            try
            {
                msg = JsonConvert.DeserializeObject<WsMessage>(json);
            }
            catch (Exception ex)
            {
                AppendLog("WS parse error: " + ex.Message);
                return;
            }

            if (msg == null)
            {
                AppendLog("WS empty message.");
                return;
            }

            string role = msg.type == "user_message" ? "USER" : "ASSISTANT";
            string time = string.IsNullOrWhiteSpace(msg.timestamp) ? DateTime.Now.ToString("HH:mm:ss") : msg.timestamp;
            AppendLog($"[{time}] {role}: {msg.text}");
        }

        private async Task CloseWebSocketAsync()
        {
            try
            {
                _wsCts?.Cancel();
            }
            catch
            {
            }

            if (_ws != null)
            {
                try
                {
                    if (_ws.State == WebSocketState.Open || _ws.State == WebSocketState.CloseReceived)
                    {
                        await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "closing", CancellationToken.None);
                    }
                }
                catch
                {
                }

                _ws.Dispose();
                _ws = null;
            }

            _wsCts?.Dispose();
            _wsCts = null;
            _receiveTask = null;
        }

        private void AppendLog(string line)
        {
            _logQueue.Enqueue(line);
        }

        private void FlushLogsToUi()
        {
            bool changed = false;
            while (_logQueue.TryDequeue(out string line))
            {
                _logBuffer.AppendLine(line);
                changed = true;
            }

            if (!changed)
                return;

            if (_logBuffer.Length > MaxLogLength)
            {
                _logBuffer.Remove(0, _logBuffer.Length - MaxLogLength);
            }

            if (_logText != null)
                _logText.text = _logBuffer.ToString();
            if (_legacyLogText != null)
                _legacyLogText.text = _logBuffer.ToString();
        }

        [Serializable]
        private class StartSessionPayload
        {
            public string url;
        }

        [Serializable]
        private class WsMessage
        {
            public string type;
            public string text;
            public string timestamp;
        }
    }
}
