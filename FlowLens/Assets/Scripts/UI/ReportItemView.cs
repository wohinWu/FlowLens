using System;
using FlowLens.Data;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 观鸟报告卡片。决策收敛为 3 种（对应功能需求文档 §175-183）：
    ///   ① 确认完成（两步：已验证完成 / 待验证）
    ///   ② 删除并停止观察（归档巢记 + 中止观察）
    ///   ③ 忽略本次（系统继续观察）
    /// 另提供「查看节点」快速跳回对应节点详情。
    /// </summary>
    public class ReportItemView : MonoBehaviour
    {
        [Header("Texts")]
        [SerializeField] private TMP_Text _nodeText;
        [SerializeField] private TMP_Text _typeText;
        [SerializeField] private TMP_Text _summaryText;
        [SerializeField] private TMP_Text _evidenceText;
        [SerializeField] private TMP_Text _statusText;

        [Header("Base Actions（一排三按钮 + 查看节点）")]
        [Tooltip("基础按钮所在容器，点「确认完成」时会隐藏它、展开两步确认组；可选。")]
        [SerializeField] private GameObject _baseActionRow;
        [SerializeField] private Button _confirmButton;      // 确认完成 → 展开两步组
        [SerializeField] private Button _stopButton;         // 删除并停止观察
        [SerializeField] private Button _ignoreButton;       // 忽略本次
        [SerializeField] private Button _viewNodeButton;     // 查看节点

        [Header("Confirm Two-Step（默认隐藏）")]
        [SerializeField] private GameObject _confirmGroup;
        [SerializeField] private Button _verifiedButton;     // 已验证完成 → confirmed
        [SerializeField] private Button _pendingButton;      // 待验证 → marked_pending
        [SerializeField] private Button _confirmBackButton;  // 返回

        public Action<string, UserDecision> OnDecision;
        public Action<string> OnViewNode;

        private string _reportId;
        private string _nodeId;

        private void Awake()
        {
            Wire(_confirmButton, () => ShowConfirmGroup(true), UiStrings.BtnConfirm);
            Wire(_stopButton, () => OnDecision?.Invoke(_reportId, UserDecision.stopped_observing), UiStrings.BtnStopObserving);
            Wire(_ignoreButton, () => OnDecision?.Invoke(_reportId, UserDecision.ignored), UiStrings.BtnIgnore);
            Wire(_viewNodeButton, () => OnViewNode?.Invoke(_nodeId), UiStrings.BtnViewNode);

            Wire(_verifiedButton, () => OnDecision?.Invoke(_reportId, UserDecision.confirmed), UiStrings.BtnConfirmVerified);
            Wire(_pendingButton, () => OnDecision?.Invoke(_reportId, UserDecision.marked_pending), UiStrings.BtnConfirmPending);
            Wire(_confirmBackButton, () => ShowConfirmGroup(false), UiStrings.BtnConfirmBack);
        }

        public void Bind(ObservationReport report, string nodeTitle)
        {
            if (report == null) return;
            _reportId = report.reportId;
            _nodeId = report.nodeId;

            if (_nodeText != null) _nodeText.text = nodeTitle ?? string.Empty;
            if (_typeText != null) _typeText.text = TypeLabel(report.reportType);
            if (_summaryText != null) _summaryText.text = report.summary ?? string.Empty;
            if (_evidenceText != null)
                _evidenceText.text = report.evidence != null
                    ? $"证据（{report.evidence.confidence:0.00}）：{report.evidence.quote}"
                    : string.Empty;
            if (_statusText != null) _statusText.text = StatusLabel(report);

            bool actionable = report.reportStatus == ReportStatus.pending || report.reportStatus == ReportStatus.stale;
            SetActive(_confirmButton, actionable);
            SetActive(_stopButton, actionable);
            SetActive(_ignoreButton, actionable);
            // 查看节点始终可用（即使只读历史也能跳转）。
            ShowConfirmGroup(false);
        }

        private void ShowConfirmGroup(bool show)
        {
            if (_confirmGroup != null) _confirmGroup.SetActive(show);
            if (_baseActionRow != null) _baseActionRow.SetActive(!show);
        }

        private static string TypeLabel(ReportType type)
        {
            switch (type)
            {
                case ReportType.blocked: return "阻塞";
                case ReportType.drifted: return "偏移";
                case ReportType.branched: return "新分支";
                case ReportType.pending_verification: return "待验证";
                default: return "候选完成";
            }
        }

        private static string StatusLabel(ObservationReport report)
        {
            switch (report.reportStatus)
            {
                case ReportStatus.resolved: return $"已处理（{report.userDecision}）";
                case ReportStatus.superseded: return "已被新报告替代";
                case ReportStatus.expired: return "已过期";
                case ReportStatus.stale: return "等待处理（已变旧）";
                default: return "待你确认";
            }
        }

        private static void Wire(Button button, UnityEngine.Events.UnityAction action, string label)
        {
            if (button == null) return;
            button.onClick.AddListener(action);
            var t = button.GetComponentInChildren<TMP_Text>();
            if (t != null) t.text = label;
        }

        private static void SetActive(Button button, bool active)
        {
            if (button != null) button.gameObject.SetActive(active);
        }
    }
}
