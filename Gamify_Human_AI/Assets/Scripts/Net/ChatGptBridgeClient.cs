using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
        [SerializeField] private bool _autoStartWhenNoButton = true;
        [SerializeField] private string _fallbackTargetUrl = "https://kimi.moonshot.cn/";

        [Header("Progress Context (manual input for testing)")]
        [SerializeField] private string _journeyId = "journey_unity_manual";
        [SerializeField] private string _nodeId = "node_manual_01";
        [SerializeField] private string _nodeTitle = "当前子任务标题";
        [TextArea(2, 5)]
        [SerializeField] private string _nodeDescription = "请在这里填写你要判定是否完成的子任务内容。";
        [SerializeField] private string _nodeStatus = "in_progress";
        [SerializeField] private string _roleId = "role_researcher_01";
        [SerializeField] private string _roleName = "Researcher";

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
        private bool _hasAutoStarted;

        private void Awake()
        {
            if (_startButton != null)
                _startButton.onClick.AddListener(OnClickStart);
        }

        private void Start()
        {
            // 没有绑定按钮时自动启动，方便在纯后端联调阶段直接看 Console。
            if (_autoStartWhenNoButton && _startButton == null && !_hasAutoStarted)
            {
                _hasAutoStarted = true;
                AppendLog("No start button bound, auto starting session.");
                OnClickStart();
            }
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
                    : _fallbackTargetUrl);

            string endpoint = _httpBaseUrl.TrimEnd('/') + "/start-session";
            string payload = JsonConvert.SerializeObject(new StartSessionPayload { url = url });
            byte[] bodyRaw = Encoding.UTF8.GetBytes(payload);

            // 先绑定“当前子任务上下文”，后续 Playwright 抓到 assistant 回复就会按这个任务判定完成情况。
            yield return BindProgressContextFlow();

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

        private IEnumerator BindProgressContextFlow()
        {
            string endpoint = _httpBaseUrl.TrimEnd('/') + "/agent/progress-context";
            string payload = JsonConvert.SerializeObject(new
            {
                journey_id = _journeyId,
                node = new
                {
                    node_id = _nodeId,
                    title = _nodeTitle,
                    description = _nodeDescription,
                    status = _nodeStatus,
                    assigned_role_id = _roleId
                },
                role = new
                {
                    role_id = _roleId,
                    name = _roleName
                },
                rules = new
                {
                    min_confidence_to_mark_progress = 0.65,
                    min_confidence_to_mark_completion = 0.85,
                    language = "zh-CN"
                },
                window_id = "playwright_chat_window_01"
            });

            byte[] bodyRaw = Encoding.UTF8.GetBytes(payload);
            using (var req = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Accept", "application/json");
                req.timeout = 20;

                AppendLog($"POST {endpoint} (bind node={_nodeId})");
                yield return req.SendWebRequest();

                bool ok = req.responseCode >= 200 && req.responseCode < 300;
                string resp = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                if (!ok)
                {
                    AppendLog($"Bind progress context failed: code={req.responseCode}, err={req.error}, body={resp}");
                }
                else
                {
                    AppendLog($"Bind progress context ok: {resp}");
                }
            }
        }

        private async Task EnsureWebSocketConnectedAsync()
        {
            if (_ws != null && _ws.State == WebSocketState.Open)
            {
                AppendLog("WebSocket already connected.");
                return;
            }

            await CloseWebSocketAsync();

            List<string> candidates = BuildWsCandidates(_wsUrl);
            Exception lastEx = null;

            foreach (string candidate in candidates)
            {
                for (int attempt = 1; attempt <= 3; attempt++)
                {
                    _ws = new ClientWebSocket();
                    _wsCts = new CancellationTokenSource();
                    try
                    {
                        _ws.Options.Proxy = null;
                    }
                    catch
                    {
                    }

                    try
                    {
                        AppendLog($"Connecting WebSocket: {candidate} (attempt {attempt}/3)");
                        await _ws.ConnectAsync(new Uri(candidate), _wsCts.Token);
                        _wsUrl = candidate;
                        AppendLog("WebSocket connected.");
                        _receiveTask = Task.Run(() => ReceiveLoopAsync(_ws, _wsCts.Token));
                        return;
                    }
                    catch (Exception ex)
                    {
                        lastEx = ex;
                        AppendLog($"WebSocket connect failed: {ex.Message}");
                        await CloseWebSocketAsync();
                        await Task.Delay(250);
                    }
                }
            }

            AppendLog("WebSocket connect failed finally: " + (lastEx != null ? lastEx.ToString() : "unknown"));
        }

        private static List<string> BuildWsCandidates(string configuredUrl)
        {
            var list = new List<string>();
            if (!string.IsNullOrWhiteSpace(configuredUrl))
            {
                list.Add(configuredUrl.Trim());
            }

            // 常见本地回环地址兜底，防止 127.0.0.1 / localhost 差异导致连接失败。
            if (!list.Contains("ws://127.0.0.1:8000/ws"))
                list.Add("ws://127.0.0.1:8000/ws");
            if (!list.Contains("ws://localhost:8000/ws"))
                list.Add("ws://localhost:8000/ws");
            if (!list.Contains("ws://127.0.0.1:8000/ws/"))
                list.Add("ws://127.0.0.1:8000/ws/");
            if (!list.Contains("ws://localhost:8000/ws/"))
                list.Add("ws://localhost:8000/ws/");

            return list;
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
            // 新增：优先处理结构化进展判定事件，避免被旧 WsMessage 结构吞掉关键信息。
            ProgressEventEnvelope progressEvt = null;
            try
            {
                progressEvt = JsonConvert.DeserializeObject<ProgressEventEnvelope>(json);
            }
            catch
            {
                // ignore and fallback
            }

            if (progressEvt != null && !string.IsNullOrWhiteSpace(progressEvt.type) &&
                (progressEvt.type == "progress_evaluation_job_created" ||
                 progressEvt.type == "progress_evaluation_job_timeout" ||
                 progressEvt.type == "progress_evaluation_result"))
            {
                if (progressEvt.type == "progress_evaluation_result")
                {
                    AppendLog($"[PROGRESS] status={progressEvt.status}, job={progressEvt.job_id}");
                    AppendLog($"[PROGRESS] result={ShortJson(progressEvt.result)}");
                }
                else if (progressEvt.type == "progress_evaluation_job_created")
                {
                    AppendLog($"[PROGRESS] job created: {progressEvt.job_id}");
                }
                else
                {
                    AppendLog($"[PROGRESS] job timeout: {progressEvt.job_id}");
                }
                return;
            }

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

        private static string ShortJson(object obj)
        {
            if (obj == null)
                return "(null)";
            string text = obj is string s ? s : JsonConvert.SerializeObject(obj);
            return text.Length <= 600 ? text : text.Substring(0, 600) + "...(truncated)";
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
            // 即使没有绑定 UI 文本，也能在 Unity Console 看到联调日志。
            UnityEngine.Debug.Log("[ChatGptBridgeClient] " + line);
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

        [Serializable]
        private class ProgressEventEnvelope
        {
            public string type;
            public string job_id;
            public string status;
            public object result;
        }
    }
}
