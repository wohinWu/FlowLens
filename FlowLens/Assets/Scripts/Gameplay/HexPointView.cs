using System;
using FlowLens.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 单个六边形观察点视图：展示标题/状态着色，转发点击与悬停。
    /// 不直接读写 WorkspaceState。
    /// </summary>
    public class HexPointView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("UI")]
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _statusText;

        [Header("Status Colors (UI 展示 4 态 + 阻塞)")]
        [SerializeField] private Color _notStarted = new Color(0.75f, 0.75f, 0.75f);
        [SerializeField] private Color _inProgress = new Color(0.45f, 0.62f, 0.85f);
        [SerializeField] private Color _candidate = new Color(0.95f, 0.82f, 0.45f);
        [SerializeField] private Color _verified = new Color(0.45f, 0.78f, 0.55f);
        [SerializeField] private Color _blocked = new Color(0.85f, 0.5f, 0.5f);

        [Header("Suggested (鸟影候选态)")]
        [Tooltip("系统建议、用户尚未确认的观察点：整体半透明、可选显示鸟影图标。")]
        [SerializeField] private GameObject _shadowIcon;
        [SerializeField, Range(0.1f, 1f)] private float _suggestedAlpha = 0.4f;

        public Action<string> OnClicked;
        public Action<string> OnHoverEnter;
        public Action<string> OnHoverExit;

        private string _nodeId;
        private bool _bound;

        private void Awake()
        {
            if (_button != null) _button.onClick.AddListener(HandleClick);
        }

        private void OnDestroy()
        {
            if (_button != null) _button.onClick.RemoveListener(HandleClick);
        }

        public void Bind(string nodeId, string title, PointStatus status, bool isLeaf, bool isSuggested = false)
        {
            _nodeId = nodeId;
            _bound = !string.IsNullOrWhiteSpace(nodeId);

            if (_titleText != null) _titleText.text = title ?? string.Empty;
            if (_statusText != null) _statusText.text = isSuggested ? UI.UiStrings.StatusSuggested : StatusLabel(status, isLeaf);

            if (_background != null)
            {
                var color = StatusColor(status);
                if (isSuggested) color.a *= _suggestedAlpha; // 鸟影：半透明呈现
                _background.color = color;
            }

            if (_shadowIcon != null) _shadowIcon.SetActive(isSuggested);
            if (_button != null) _button.interactable = _bound;
            gameObject.SetActive(true);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_bound) OnHoverEnter?.Invoke(_nodeId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_bound) OnHoverExit?.Invoke(_nodeId);
        }

        private void HandleClick()
        {
            if (_bound) OnClicked?.Invoke(_nodeId);
        }

        private Color StatusColor(PointStatus status)
        {
            switch (status)
            {
                case PointStatus.in_progress: return _inProgress;
                case PointStatus.candidate_complete:
                case PointStatus.pending_verification: return _candidate;
                case PointStatus.verified_complete: return _verified;
                case PointStatus.blocked:
                case PointStatus.drifted:
                case PointStatus.branched: return _blocked;
                default: return _notStarted;
            }
        }

        private static string StatusLabel(PointStatus status, bool isLeaf)
        {
            switch (status)
            {
                case PointStatus.in_progress: return UI.UiStrings.StatusInProgress;
                case PointStatus.candidate_complete: return UI.UiStrings.StatusCandidate;
                case PointStatus.pending_verification: return UI.UiStrings.StatusPending;
                case PointStatus.verified_complete: return UI.UiStrings.StatusVerified;
                case PointStatus.blocked: return UI.UiStrings.StatusBlocked;
                default: return UI.UiStrings.StatusNotStarted;
            }
        }
    }
}
