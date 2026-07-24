using System;
using System.Collections.Generic;
using FlowLens.Data;
using FlowLens.Manager;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    /// <summary>
    /// 观鸟报告面板。以「翻页」形式一次处理一条待处理报告（pending / stale），
    /// 处理用户决策：确认完成 / 标记待验证 / 继续观察 / 拆分新节点 / 忽略（§5.5 + §6.6）。
    /// 决策通过 WorkspaceManager 更新节点状态、写 Journal、同步地图。
    /// 已处理/被替代/过期的历史不进入翻页队列（归巢记）。
    /// </summary>
    public class ReportTimelinePanel : MonoBehaviour
    {
        [Header("Panel Root")]
        [SerializeField] private GameObject _panelRoot;

        [Header("Texts")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _countText;   // 待处理 N · 第 i/N
        [SerializeField] private TMP_Text _emptyText;

        [Header("Report Card (单条)")]
        [SerializeField] private RectTransform _itemContainer;
        [SerializeField] private ReportItemView _itemPrefab;

        [Header("Buttons")]
        [SerializeField] private Button _prevButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Button _closeButton;

        /// <summary>请求跳转到某节点的详情页（由 MapSceneController 处理）。</summary>
        public Action<string> OnViewNode;
        /// <summary>某节点因决策而停止观察，需注销后端 watcher（参数为 nodeId）。</summary>
        public Action<string> OnObservationStopped;

        private readonly List<ObservationReport> _queue = new List<ObservationReport>();
        private ReportItemView _card;
        private int _index;
        private bool _subscribed;

        private void Awake()
        {
            if (_closeButton != null) _closeButton.onClick.AddListener(Hide);
            if (_prevButton != null) { _prevButton.onClick.AddListener(Prev); SetLabel(_prevButton, UiStrings.BtnPrevReport); }
            if (_nextButton != null) { _nextButton.onClick.AddListener(Next); SetLabel(_nextButton, UiStrings.BtnNextReport); }
        }

        private void OnEnable()
        {
            if (!_subscribed && WorkspaceManager.Instance != null)
            {
                WorkspaceManager.Instance.OnReportsChanged += HandleReportsChanged;
                _subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_subscribed && WorkspaceManager.Instance != null)
            {
                WorkspaceManager.Instance.OnReportsChanged -= HandleReportsChanged;
                _subscribed = false;
            }
        }

        public void Show()
        {
            if (_titleText != null) _titleText.text = UiStrings.ReportTitle;
            SetActive(true);
            _index = 0;
            Refresh();
        }

        public void Hide() => SetActive(false);

        private void HandleReportsChanged(WorkspaceState _) => Refresh();

        // 重建待处理队列（pending / stale，按时间倒序），并尽量保持当前 index。
        private void Refresh()
        {
            BuildQueue();
            if (_queue.Count == 0) { _index = 0; }
            else if (_index >= _queue.Count) { _index = _queue.Count - 1; }
            else if (_index < 0) { _index = 0; }
            RenderCurrent();
        }

        private void BuildQueue()
        {
            _queue.Clear();
            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            if (state == null || state.reports == null) return;
            foreach (var r in state.reports)
            {
                if (r == null) continue;
                if (r.reportStatus == ReportStatus.pending || r.reportStatus == ReportStatus.stale)
                    _queue.Add(r);
            }
            _queue.Sort((a, b) => b.createdAt.CompareTo(a.createdAt));
        }

        private void RenderCurrent()
        {
            ClearCard();
            bool empty = _queue.Count == 0;
            SetEmpty(empty);
            UpdateCount();
            UpdateNav();
            if (empty || _itemPrefab == null || _itemContainer == null) return;

            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var report = _queue[_index];
            var node = WorkspaceQueryService.GetNodeById(state, report.nodeId);
            _card = Instantiate(_itemPrefab, _itemContainer);
            _card.Bind(report, node != null ? node.title : report.nodeId);
            _card.OnDecision = HandleDecision;
            _card.OnViewNode = nodeId => OnViewNode?.Invoke(nodeId);
        }

        private void Prev()
        {
            if (_index <= 0) return;
            _index--;
            RenderCurrent();
        }

        private void Next()
        {
            if (_index >= _queue.Count - 1) return;
            _index++;
            RenderCurrent();
        }

        private void UpdateCount()
        {
            if (_countText == null) return;
            _countText.text = _queue.Count == 0
                ? string.Empty
                : UiStrings.ReportPagerCount(_queue.Count, _index + 1, _queue.Count);
        }

        private void UpdateNav()
        {
            if (_prevButton != null) _prevButton.interactable = _index > 0;
            if (_nextButton != null) _nextButton.interactable = _index < _queue.Count - 1;
        }

        private void HandleDecision(string reportId, UserDecision decision)
        {
            // 记住 nodeId：确认完成/中止观察会停止观察，需通知上层注销后端 watcher。
            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var report = WorkspaceQueryService.GetReportById(state, reportId);
            string nodeId = report != null ? report.nodeId : null;

            WorkspaceManager.Instance.ResolveReport(reportId, decision);

            if (!string.IsNullOrEmpty(nodeId) &&
                (decision == UserDecision.confirmed || decision == UserDecision.stopped_observing))
            {
                OnObservationStopped?.Invoke(nodeId);
            }

            // 决策后该条离开队列：保持 index（自动落到原下一条），Refresh 会夹紧越界。
            Refresh();
        }

        private void SetEmpty(bool empty)
        {
            if (_emptyText != null)
            {
                _emptyText.gameObject.SetActive(empty);
                _emptyText.text = UiStrings.NoNewProgress;
            }
        }

        private void ClearCard()
        {
            if (_card != null) { Destroy(_card.gameObject); _card = null; }
        }

        private void SetActive(bool active)
        {
            if (_panelRoot != null) { _panelRoot.SetActive(active); if (active) _panelRoot.transform.SetAsLastSibling(); }
            else gameObject.SetActive(active);
        }

        private static void SetLabel(Button button, string text)
        {
            if (button == null) return;
            var t = button.GetComponentInChildren<TMP_Text>();
            if (t != null) t.text = text;
        }
    }
}
