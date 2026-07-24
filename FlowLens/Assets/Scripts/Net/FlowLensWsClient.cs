using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FlowLens.Data;
using Newtonsoft.Json;
using UnityEngine;

namespace FlowLens.Net
{
    /// <summary>
    /// FlowLens WebSocket 客户端。订阅后端 /ws，接收 observation_report 等推送，
    /// 在主线程把报告应用到 WorkspaceManager。可跨场景常驻。
    /// </summary>
    public class FlowLensWsClient : MonoBehaviour
    {
        [Header("Backend")]
        [SerializeField] private string _wsUrl = "ws://127.0.0.1:8000/ws";
        [SerializeField] private bool _autoConnectOnStart = true;
        [SerializeField] private bool _applyReportsToWorkspace = true;

        public static FlowLensWsClient Instance { get; private set; }

        /// <summary>收到并应用一条报告后触发（主线程）。</summary>
        public event Action<ObservationReport> OnReportReceived;

        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<string> _incoming = new ConcurrentQueue<string>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (_autoConnectOnStart)
                _ = ConnectAsync();
        }

        private void Update()
        {
            while (_incoming.TryDequeue(out string json))
                HandleMessageOnMainThread(json);
        }

        private void OnDestroy()
        {
            _ = CloseAsync();
            if (Instance == this) Instance = null;
        }

        public async Task ConnectAsync()
        {
            await CloseAsync();
            foreach (string candidate in BuildCandidates(_wsUrl))
            {
                _ws = new ClientWebSocket();
                _cts = new CancellationTokenSource();
                try { _ws.Options.Proxy = null; } catch { }

                try
                {
                    await _ws.ConnectAsync(new Uri(candidate), _cts.Token);
                    _wsUrl = candidate;
                    _ = Task.Run(() => ReceiveLoopAsync(_ws, _cts.Token));
                    Debug.Log($"[FlowLensWsClient] connected: {candidate}");
                    return;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[FlowLensWsClient] connect failed {candidate}: {ex.Message}");
                    await CloseAsync();
                    await Task.Delay(200);
                }
            }
        }

        private static List<string> BuildCandidates(string configured)
        {
            var list = new List<string>();
            if (!string.IsNullOrWhiteSpace(configured)) list.Add(configured.Trim());
            foreach (var c in new[] { "ws://127.0.0.1:8000/ws", "ws://localhost:8000/ws" })
                if (!list.Contains(c)) list.Add(c);
            return list;
        }

        private async Task ReceiveLoopAsync(ClientWebSocket ws, CancellationToken token)
        {
            var buffer = new byte[8192];
            var sb = new StringBuilder(8192);
            try
            {
                while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
                {
                    var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    if (!result.EndOfMessage) continue;
                    _incoming.Enqueue(sb.ToString());
                    sb.Clear();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Debug.LogWarning("[FlowLensWsClient] receive error: " + ex.Message); }
        }

        private void HandleMessageOnMainThread(string json)
        {
            WsEnvelope env = null;
            try { env = JsonConvert.DeserializeObject<WsEnvelope>(json); }
            catch { return; }
            if (env == null || env.type != "observation_report") return;

            ObservationReportMessage msg;
            try { msg = JsonConvert.DeserializeObject<ObservationReportMessage>(json); }
            catch { return; }
            if (msg?.report == null) return;

            var report = MapToDomain(msg.report);
            if (report == null) return;

            if (_applyReportsToWorkspace && WorkspaceManager.Instance.HasActiveWorkspace)
            {
                var active = WorkspaceManager.Instance.GetActiveWorkspace();
                // 仅应用属于当前工作区的报告
                if (active != null && (string.IsNullOrEmpty(report.workspaceId) || report.workspaceId == active.workspaceId))
                {
                    var applied = WorkspaceManager.Instance.ApplyIncomingReport(report);
                    OnReportReceived?.Invoke(applied);
                    return;
                }
            }

            OnReportReceived?.Invoke(report);
        }

        private static ObservationReport MapToDomain(ReportDto dto)
        {
            if (dto == null) return null;
            var report = new ObservationReport
            {
                reportId = dto.report_id,
                workspaceId = dto.workspace_id,
                nodeId = dto.node_id,
                title = dto.title ?? string.Empty,
                summary = dto.summary ?? string.Empty,
                suggestedActions = dto.suggested_actions ?? new List<string>(),
                createdAt = dto.created_at,
                reportStatus = ReportStatus.pending,
                userDecision = UserDecision.none,
            };

            report.reportType = ParseEnum(dto.report_type, ReportType.candidate_complete);
            report.possibleStatus = ParseEnum(dto.possible_status, PointStatus.candidate_complete);

            if (dto.evidence != null)
            {
                report.evidence = new Evidence
                {
                    sourceLabel = dto.evidence.source_label ?? string.Empty,
                    quote = dto.evidence.quote ?? string.Empty,
                    rule = dto.evidence.rule ?? string.Empty,
                    confidence = dto.evidence.confidence,
                };
            }
            return report;
        }

        private static T ParseEnum<T>(string value, T fallback) where T : struct
        {
            if (!string.IsNullOrWhiteSpace(value) && Enum.TryParse<T>(value, true, out var parsed))
                return parsed;
            return fallback;
        }

        private async Task CloseAsync()
        {
            try { _cts?.Cancel(); } catch { }
            if (_ws != null)
            {
                try
                {
                    if (_ws.State == WebSocketState.Open || _ws.State == WebSocketState.CloseReceived)
                        await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "closing", CancellationToken.None);
                }
                catch { }
                _ws.Dispose();
                _ws = null;
            }
            _cts?.Dispose();
            _cts = null;
        }
    }
}
