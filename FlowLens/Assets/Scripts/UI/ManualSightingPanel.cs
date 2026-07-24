using System;
using System.Collections;
using FlowLens.Data;
using FlowLens.Manager;
using FlowLens.Net;
using FlowLens.UI;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 手动添加观鸟报告：粘贴摘要 -> 调 /agent/manual-sighting -> 生成候选报告。
    /// 报告不会自动改地图，由用户在报告页确认。
    /// </summary>
    public class ManualSightingPanel : MonoBehaviour
    {
        [Header("Panel Root")]
        [SerializeField] private GameObject _panelRoot;

        [Header("Texts")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _subtitleText;
        [SerializeField] private TMP_Text _helperText;
        [SerializeField] private TMP_Text _statusText;

        [Header("Input")]
        [SerializeField] private TMP_InputField _summaryInput;

        [Header("Buttons")]
        [SerializeField] private Button _submitButton;
        [SerializeField] private Button _closeButton;

        [Header("Backend")]
        [SerializeField] private string _backendBaseUrl = "http://127.0.0.1:8000";

        public Action<ObservationReport> OnReportCreated;

        private readonly FlowLensHttpClient _http = new FlowLensHttpClient();
        private string _nodeId;
        private bool _busy;

        private void Awake()
        {
            _http.BaseUrl = string.IsNullOrWhiteSpace(_backendBaseUrl) ? "http://127.0.0.1:8000" : _backendBaseUrl.Trim();
            if (_submitButton != null)
            {
                _submitButton.onClick.AddListener(HandleSubmit);
                SetLabel(_submitButton, UiStrings.BtnCreateSuggestedReport);
            }
            if (_closeButton != null) _closeButton.onClick.AddListener(Hide);
        }

        public void Show(string nodeId)
        {
            _nodeId = nodeId;
            if (_titleText != null) _titleText.text = UiStrings.ManualTitle;
            if (_subtitleText != null) _subtitleText.text = UiStrings.ManualSubtitle;
            if (_helperText != null) _helperText.text = UiStrings.ManualHelper;
            if (_statusText != null) _statusText.text = string.Empty;
            if (_summaryInput != null)
            {
                _summaryInput.text = string.Empty;
                if (_summaryInput.placeholder is TMP_Text ph) ph.text = UiStrings.ManualPlaceholder;
            }
            SetActive(true);
        }

        public void Hide() => SetActive(false);

        private void HandleSubmit()
        {
            if (_busy) return;
            string text = _summaryInput != null ? (_summaryInput.text ?? string.Empty).Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                if (_statusText != null) _statusText.text = "请先粘贴一段摘要。";
                return;
            }
            StartCoroutine(SubmitFlow(text));
        }

        private IEnumerator SubmitFlow(string text)
        {
            _busy = true;
            if (_submitButton != null) _submitButton.interactable = false;
            if (_statusText != null) _statusText.text = "正在生成候选报告…";

            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var node = WorkspaceQueryService.GetNodeById(state, _nodeId);

            var dto = new ManualSightingRequestDto
            {
                workspace_id = state != null ? state.workspaceId : string.Empty,
                node_id = _nodeId,
                node_title = node != null ? node.title : string.Empty,
                node_description = node != null ? node.description : string.Empty,
                summary_text = text,
            };

            bool ok = false; string body = string.Empty;
            yield return _http.ManualSighting(JsonConvert.SerializeObject(dto), (s, b) => { ok = s; body = b ?? string.Empty; });

            if (_submitButton != null) _submitButton.interactable = true;
            _busy = false;

            if (!ok)
            {
                if (_statusText != null) _statusText.text = UiStrings.LinkFailure;
                yield break;
            }

            ReportDto reportDto = null;
            try { reportDto = JsonConvert.DeserializeObject<ReportDto>(body); }
            catch (Exception ex) { Debug.LogWarning("[ManualSightingPanel] parse failed: " + ex.Message); }

            if (reportDto == null)
            {
                if (_statusText != null) _statusText.text = UiStrings.LinkFailure;
                yield break;
            }

            var report = MapReport(reportDto);
            // 直接应用（WS 推送的同 reportId 会被去重忽略）
            var applied = WorkspaceManager.Instance.ApplyIncomingReport(report);
            OnReportCreated?.Invoke(applied);
            if (_statusText != null) _statusText.text = "已生成候选报告，请在观鸟报告中确认。";
        }

        private static ObservationReport MapReport(ReportDto dto)
        {
            var report = new ObservationReport
            {
                reportId = dto.report_id,
                workspaceId = dto.workspace_id,
                nodeId = dto.node_id,
                title = dto.title ?? string.Empty,
                summary = dto.summary ?? string.Empty,
                suggestedActions = dto.suggested_actions ?? new System.Collections.Generic.List<string>(),
                createdAt = dto.created_at,
                reportStatus = ReportStatus.pending,
            };
            if (Enum.TryParse<ReportType>(dto.report_type, true, out var rt)) report.reportType = rt;
            if (Enum.TryParse<PointStatus>(dto.possible_status, true, out var ps)) report.possibleStatus = ps;
            if (dto.evidence != null)
                report.evidence = new Evidence
                {
                    sourceLabel = dto.evidence.source_label ?? string.Empty,
                    quote = dto.evidence.quote ?? string.Empty,
                    rule = dto.evidence.rule ?? string.Empty,
                    confidence = dto.evidence.confidence,
                };
            return report;
        }

        private void SetActive(bool active)
        {
            if (_panelRoot != null) { _panelRoot.SetActive(active); if (active) _panelRoot.transform.SetAsLastSibling(); }
            else gameObject.SetActive(active);
        }

        private static void SetLabel(Button button, string text)
        {
            var l = button.GetComponentInChildren<TMP_Text>();
            if (l != null) l.text = text;
        }
    }
}
