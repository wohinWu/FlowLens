using System.Collections.Generic;
using FlowLens.Data;
using FlowLens.Manager;
using FlowLens.Platform;
using FlowLens.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlowLens.Gameplay
{
    using BirdState = TelescopeBirdStage.BirdState;

    /// <summary>
    /// 望远镜视角控制器（桌面右下角悬浮窗）。
    /// 中心展示「正在观察：{节点}」与观鸟三态；边缘 peripheral 气泡提示其他节点动静。
    /// 观鸟三态由 <see cref="TelescopeBirdStage"/> 的三层舞台（背景/鸟/前景）表现。
    /// </summary>
    public class TelescopeController : MonoBehaviour
    {
        // 三态语义复用 TelescopeBirdStage.BirdState（Quiet/Shadow/Sighted）。
        [Header("Center")]
        [SerializeField] private TMP_Text _observingText;
        [SerializeField] private TMP_Text _stateText;
        [Tooltip("三层鸟舞台（背景/鸟/前景），按状态驱动。")]
        [SerializeField] private TelescopeBirdStage _birdStage;

        [Header("Peripheral")]
        [SerializeField] private RectTransform _bubbleContainer;
        [SerializeField] private PeripheralBubble _bubblePrefab;
        [SerializeField] private TMP_Text _otherActiveText;

        [Header("Buttons")]
        [SerializeField] private Button _viewReportButton;
        [Tooltip("返回地图（合并了原「返回」与「切换观察点」：切换观察目标改为回地图点选节点）。")]
        [SerializeField] private Button _mapButton;
        [SerializeField] private Button _pauseButton;

        [Header("Inline Report (可选)")]
        [SerializeField] private ReportTimelinePanel _reportPanel;

        private readonly List<PeripheralBubble> _bubbles = new List<PeripheralBubble>();
        private string _currentNodeId;
        private bool _paused;

        private void Awake()
        {
            WorkspaceManager.Initialize();
            if (_viewReportButton != null) { _viewReportButton.onClick.AddListener(OnViewReport); SetLabel(_viewReportButton, UiStrings.BtnViewReport); }
            if (_mapButton != null) { _mapButton.onClick.AddListener(OnBack); SetLabel(_mapButton, UiStrings.BtnBackToMap); }
            if (_pauseButton != null) { _pauseButton.onClick.AddListener(OnPause); SetLabel(_pauseButton, UiStrings.BtnPauseObservation); }
        }

        private void OnEnable()
        {
            if (WorkspaceManager.Instance != null)
                WorkspaceManager.Instance.OnReportsChanged += HandleReportsChanged;
        }

        private void OnDisable()
        {
            if (WorkspaceManager.Instance != null)
                WorkspaceManager.Instance.OnReportsChanged -= HandleReportsChanged;
        }

        private void Start()
        {
            if (DesktopWindowController.Instance != null)
                DesktopWindowController.Instance.EnterOverlayMode();

            _currentNodeId = ResolveInitialNode();
            if (_reportPanel != null) _reportPanel.Hide();
            Refresh();
        }

        private string ResolveInitialNode()
        {
            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            if (!string.IsNullOrWhiteSpace(SessionContext.SelectedNodeId) &&
                WorkspaceQueryService.GetNodeById(state, SessionContext.SelectedNodeId) != null)
                return SessionContext.SelectedNodeId;

            var observable = WorkspaceQueryService.GetObservableLeafNodes(state);
            if (observable.Count > 0) return observable[0].nodeId;

            var leaves = WorkspaceQueryService.GetLeafNodes(state);
            return leaves.Count > 0 ? leaves[0].nodeId : null;
        }

        private void HandleReportsChanged(WorkspaceState _) { if (!_paused) Refresh(); }

        private void Refresh()
        {
            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var node = WorkspaceQueryService.GetNodeById(state, _currentNodeId);

            if (node == null)
            {
                if (_observingText != null) _observingText.text = UiStrings.TelescopeTitle;
                if (_stateText != null) _stateText.text = UiStrings.TelescopeQuiet;
                SetBird(BirdState.Quiet);
                return;
            }

            if (_observingText != null) _observingText.text = UiStrings.TelescopeObserving + node.title;

            var birdState = EvaluateBird(state, node);
            SetBird(birdState);
            if (_stateText != null)
                _stateText.text = birdState switch
                {
                    BirdState.Sighted => UiStrings.TelescopeSighted,
                    BirdState.Shadow => UiStrings.TelescopeShadow,
                    _ => UiStrings.TelescopeQuiet,
                };

            RefreshPeripheral(state, node.nodeId);
        }

        private BirdState EvaluateBird(WorkspaceState state, ObservationPoint node)
        {
            var reports = WorkspaceQueryService.GetReportsForNode(state, node.nodeId);
            bool hasPending = false, hasAny = reports.Count > 0;
            foreach (var r in reports)
                if (r != null && r.reportStatus == ReportStatus.pending) { hasPending = true; break; }

            if (hasPending) return BirdState.Sighted;
            if (node.status == PointStatus.candidate_complete || node.status == PointStatus.pending_verification) return BirdState.Sighted;
            if (node.status == PointStatus.blocked || node.status == PointStatus.drifted || node.status == PointStatus.branched || hasAny)
                return BirdState.Shadow;
            return BirdState.Quiet;
        }

        private void RefreshPeripheral(WorkspaceState state, string currentNodeId)
        {
            ClearBubbles();
            int otherActive = 0;
            if (_bubblePrefab != null && _bubbleContainer != null)
            {
                foreach (var node in WorkspaceQueryService.GetObservableLeafNodes(state))
                {
                    if (node.nodeId == currentNodeId) continue;
                    var reports = WorkspaceQueryService.GetReportsForNode(state, node.nodeId);
                    bool active = false;
                    foreach (var r in reports) if (r != null && r.reportStatus == ReportStatus.pending) { active = true; break; }
                    if (!active) continue;

                    otherActive++;
                    var bubble = Instantiate(_bubblePrefab, _bubbleContainer);
                    bubble.Bind(node.nodeId, node.title);
                    bubble.OnClicked = nodeId => { _currentNodeId = nodeId; Refresh(); };
                    _bubbles.Add(bubble);
                }
            }

            if (_otherActiveText != null)
            {
                _otherActiveText.gameObject.SetActive(otherActive > 0);
                _otherActiveText.text = UiStrings.OtherPointsActive;
            }
        }

        private void SetBird(BirdState state)
        {
            if (_birdStage != null) _birdStage.SetState(state);
        }

        private void ClearBubbles()
        {
            for (int i = 0; i < _bubbles.Count; i++)
                if (_bubbles[i] != null) Destroy(_bubbles[i].gameObject);
            _bubbles.Clear();
        }

        // ── 按钮 ─────────────────────────────────────────────

        private void OnViewReport()
        {
            if (_reportPanel != null) _reportPanel.Show();
            else OnBack();
        }

        private void OnBack()
        {
            if (DesktopWindowController.Instance != null)
                DesktopWindowController.Instance.EnterFullMode();
            SessionContext.TelescopeDirty = true;
            SceneFlowManager.Instance.LoadMapScene();
        }

        private void OnPause()
        {
            _paused = !_paused;
            if (_pauseButton != null)
                SetLabel(_pauseButton, _paused ? "继续观察" : UiStrings.BtnPauseObservation);
        }

        private static void SetLabel(Button button, string text)
        {
            var l = button.GetComponentInChildren<TMP_Text>();
            if (l != null) l.text = text;
        }
    }
}
