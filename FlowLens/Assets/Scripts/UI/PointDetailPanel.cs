using System;
using FlowLens.Data;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 观察点详情面板。叶子节点显示完整操作；非叶子节点仅展示（§6.5 仅叶子可观察）。
    /// 标题与描述采用内联编辑（悬浮下划线提示 → 点击直接编辑），不再使用独立的重命名/编辑按钮。
    /// </summary>
    public class PointDetailPanel : MonoBehaviour
    {
        [Header("Panel Root")]
        [SerializeField] private GameObject _panelRoot;

        [Header("Inline Editable (标题 / 描述)")]
        [SerializeField] private InlineEditableText _titleEdit;
        [SerializeField] private InlineEditableText _descEdit;

        [Header("Texts")]
        [SerializeField] private TMP_Text _statusText;
        [SerializeField] private TMP_Text _assigneeText;
        [SerializeField] private TMP_Text _noThreadHint;

        [Header("Leaf-only Buttons")]
        [SerializeField] private Button _expandButton;
        [SerializeField] private Button _deleteButton;
        [SerializeField] private Button _linkButton;
        [SerializeField] private Button _telescopeButton;

        [Header("Common Buttons")]
        [SerializeField] private Button _closeButton;

        /// <summary>内联提交标题：返回是否被接受（标题为空会被拒绝）。</summary>
        public Func<string, string, bool> OnTitleCommit;

        /// <summary>内联提交描述：返回是否被接受。</summary>
        public Func<string, string, bool> OnDescCommit;

        public Action<string> OnExpand;
        public Action<string> OnDelete;
        public Action<string> OnLink;
        public Action<string> OnEnterTelescope;
        public Action OnClose;

        private string _nodeId;

        private void Awake()
        {
            if (_titleEdit != null) _titleEdit.OnCommit = value => OnTitleCommit == null || OnTitleCommit.Invoke(_nodeId, value);
            if (_descEdit != null) _descEdit.OnCommit = value => OnDescCommit == null || OnDescCommit.Invoke(_nodeId, value);

            Wire(_expandButton, () => OnExpand?.Invoke(_nodeId), UiStrings.BtnExpand);
            Wire(_deleteButton, () => OnDelete?.Invoke(_nodeId), UiStrings.BtnDelete);
            Wire(_linkButton, () => OnLink?.Invoke(_nodeId), UiStrings.BtnLinkThread);
            Wire(_telescopeButton, () => OnEnterTelescope?.Invoke(_nodeId), UiStrings.BtnEnterTelescope);
            Wire(_closeButton, () => { Hide(); OnClose?.Invoke(); }, UiStrings.BtnClose);
        }

        public void ShowNode(ObservationPoint node)
        {
            if (node == null) { Hide(); return; }
            _nodeId = node.nodeId;

            bool leaf = node.isLeaf;

            // 仅叶子节点允许内联编辑；非叶子只读展示
            if (_titleEdit != null) _titleEdit.SetValue(node.title ?? string.Empty, leaf);
            if (_descEdit != null) _descEdit.SetValue(node.description ?? string.Empty, leaf);

            if (_statusText != null) _statusText.text = StatusLabel(node.status);
            if (_assigneeText != null) _assigneeText.text = AssigneeLabel(node);

            SetActiveSafe(_expandButton, leaf && node.isExpandable);
            SetActiveSafe(_deleteButton, leaf && node.isDeletable);
            SetActiveSafe(_linkButton, leaf);
            SetActiveSafe(_telescopeButton, leaf && node.HasAssignee);

            if (_noThreadHint != null)
            {
                bool showHint = leaf && !node.HasAssignee;
                _noThreadHint.gameObject.SetActive(showHint);
                _noThreadHint.text = UiStrings.DetailNoThread;
            }

            Show();
        }

        public void Show()
        {
            if (_panelRoot != null) { _panelRoot.SetActive(true); _panelRoot.transform.SetAsLastSibling(); }
            else { gameObject.SetActive(true); transform.SetAsLastSibling(); }
        }

        public void Hide()
        {
            if (_panelRoot != null) _panelRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        private static string StatusLabel(PointStatus status)
        {
            switch (status)
            {
                case PointStatus.in_progress: return UiStrings.StatusInProgress;
                case PointStatus.candidate_complete: return UiStrings.StatusCandidate;
                case PointStatus.pending_verification: return UiStrings.StatusPending;
                case PointStatus.verified_complete: return UiStrings.StatusVerified;
                case PointStatus.blocked: return UiStrings.StatusBlocked;
                default: return UiStrings.StatusNotStarted;
            }
        }

        private static string AssigneeLabel(ObservationPoint node)
        {
            switch (node.assigneeType)
            {
                case AssigneeType.user: return UiStrings.AssigneeUser;
                case AssigneeType.conversation_ai:
                    return $"{UiStrings.AssigneeConversationAi}{FormatTool(node.toolName)}";
                case AssigneeType.agent_ai:
                    return $"{UiStrings.AssigneeAgentAi}{FormatTool(node.toolName)}";
                case AssigneeType.external_tool:
                    return $"{UiStrings.AssigneeExternalTool}{FormatTool(node.toolName)}";
                default: return UiStrings.AssigneeUnassigned;
            }
        }

        private static string FormatTool(string toolName) =>
            string.IsNullOrWhiteSpace(toolName) ? string.Empty : $"（{toolName}）";

        private static void Wire(Button button, UnityEngine.Events.UnityAction action, string label)
        {
            if (button == null) return;
            button.onClick.AddListener(action);
            var t = button.GetComponentInChildren<TMP_Text>();
            if (t != null) t.text = label;
        }

        private static void SetActiveSafe(Button button, bool active)
        {
            if (button != null) button.gameObject.SetActive(active);
        }
    }
}
