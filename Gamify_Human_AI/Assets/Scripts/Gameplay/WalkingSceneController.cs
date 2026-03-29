using System;
using System.Collections;
using System.Collections.Generic;
using GamifyHumanAI.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Walking Scene 流程调度：
/// - 读取 active Journey
/// - 渲染已分配叶子节点对应的角色视图
/// - 管理角色前端状态（Working / FinishedWaitingClaim）
/// - 处理收获并落盘（完成节点 + 角色回到 Idle）
/// </summary>
public class WalkingSceneController : MonoBehaviour
{
    [Header("Actor Rendering")]
    [SerializeField] private Transform _actorContainer;
    [SerializeField] private RoleActorView _roleActorPrefab;
    [SerializeField] private int _maxActorsToDisplay = 3;

    [Header("Scene Controls")]
    [SerializeField] private Button _backToMapButton;
    [SerializeField] private TMP_Text _emptyHintText;
    [SerializeField] private Text _legacyEmptyHintText;

    [Header("Mock Monitoring (Phase 1)")]
    [SerializeField] private bool _enableMockProgressMonitoring = true;
    [SerializeField] private float _mockProgressCheckIntervalSeconds = 4f;
    [SerializeField] private float _mockCompletionChancePerCheck = 0.35f;

    private JourneyState _state;
    private readonly List<RoleActorView> _spawnedViews = new List<RoleActorView>();
    private readonly Dictionary<string, RoleActorRuntime> _runtimeByRoleId = new Dictionary<string, RoleActorRuntime>(StringComparer.Ordinal);
    private Coroutine _monitorRoutine;

    private enum FrontendRoleState
    {
        Working,
        FinishedWaitingClaim
    }

    private sealed class RoleActorRuntime
    {
        public string roleId;
        public string nodeId;
        public string taskTitle;
        public FrontendRoleState frontendState;
        public RoleActorView view;
    }

    private void Start()
    {
        BindUiEvents();
        LoadActorsFromJourney();
        StartProgressMonitoring();
    }

    private void OnDestroy()
    {
        if (_backToMapButton != null)
            _backToMapButton.onClick.RemoveListener(HandleBackToMapClicked);

        StopProgressMonitoring();

        for (int i = 0; i < _spawnedViews.Count; i++)
        {
            if (_spawnedViews[i] != null)
                _spawnedViews[i].OnClaimRequested -= ClaimRoleReward;
        }
    }

    private void BindUiEvents()
    {
        if (_backToMapButton != null)
        {
            _backToMapButton.onClick.RemoveListener(HandleBackToMapClicked);
            _backToMapButton.onClick.AddListener(HandleBackToMapClicked);
        }
    }

    private void HandleBackToMapClicked()
    {
        SceneFlowManager.Instance.LoadMapScene();
    }

    private void LoadActorsFromJourney()
    {
        ClearSpawnedActors();
        _runtimeByRoleId.Clear();

        _state = JourneyManager.Instance.GetActiveJourney();
        if (_state == null)
        {
            SetEmptyHint("Walking Scene: 当前无 active journey。");
            return;
        }

        var assignedLeafNodes = JourneyQueryService.GetAssignedLeafNodes(_state);
        if (assignedLeafNodes.Count == 0)
        {
            SetEmptyHint("暂无已分配角色任务。请先在 Map Scene 进行角色分配。");
            return;
        }

        int rendered = 0;
        for (int i = 0; i < assignedLeafNodes.Count; i++)
        {
            if (rendered >= Mathf.Max(1, _maxActorsToDisplay))
                break;

            var node = assignedLeafNodes[i];
            if (node == null || string.IsNullOrWhiteSpace(node.assignedRoleId))
                continue;

            var role = JourneyQueryService.GetRoleById(_state, node.assignedRoleId);
            if (role == null)
                continue;

            var view = SpawnRoleActorView();
            if (view == null)
                continue;

            var runtime = new RoleActorRuntime
            {
                roleId = role.roleId,
                nodeId = node.nodeId,
                taskTitle = node.title,
                frontendState = role.roleState == RoleState.FinishedWaitingClaim
                    ? FrontendRoleState.FinishedWaitingClaim
                    : FrontendRoleState.Working,
                view = view,
            };

            string taskStatus = node.status.ToString();
            view.Bind(
                role.roleId,
                node.nodeId,
                role.name,
                node.title,
                taskStatus,
                ToViewState(runtime.frontendState));
            view.OnClaimRequested += ClaimRoleReward;

            _runtimeByRoleId[runtime.roleId] = runtime;
            rendered++;
        }

        if (_runtimeByRoleId.Count == 0)
            SetEmptyHint("暂无可显示角色。");
        else
            SetEmptyHint(string.Empty);
    }

    private RoleActorView SpawnRoleActorView()
    {
        if (_roleActorPrefab == null || _actorContainer == null)
        {
            Debug.LogWarning("[WalkingSceneController] Missing actor prefab or container.");
            return null;
        }

        var view = Instantiate(_roleActorPrefab, _actorContainer);
        _spawnedViews.Add(view);
        return view;
    }

    private void ClearSpawnedActors()
    {
        for (int i = 0; i < _spawnedViews.Count; i++)
        {
            var view = _spawnedViews[i];
            if (view == null) continue;
            view.OnClaimRequested -= ClaimRoleReward;
            Destroy(view.gameObject);
        }
        _spawnedViews.Clear();
    }

    private void SetEmptyHint(string message)
    {
        if (_emptyHintText != null) _emptyHintText.text = message ?? string.Empty;
        if (_legacyEmptyHintText != null) _legacyEmptyHintText.text = message ?? string.Empty;
    }

    // ========== Progress Monitoring (Phase 1 mock) ==========

    public void StartProgressMonitoring()
    {
        StopProgressMonitoring();

        if (!_enableMockProgressMonitoring || _runtimeByRoleId.Count == 0)
            return;

        _monitorRoutine = StartCoroutine(MockProgressMonitorLoop());
    }

    public void StopProgressMonitoring()
    {
        if (_monitorRoutine != null)
        {
            StopCoroutine(_monitorRoutine);
            _monitorRoutine = null;
        }
    }

    private IEnumerator MockProgressMonitorLoop()
    {
        var wait = new WaitForSeconds(Mathf.Max(0.5f, _mockProgressCheckIntervalSeconds));

        while (true)
        {
            yield return wait;

            foreach (var pair in _runtimeByRoleId)
            {
                var runtime = pair.Value;
                if (runtime == null || runtime.frontendState != FrontendRoleState.Working)
                    continue;

                bool shouldFinish = UnityEngine.Random.value <= Mathf.Clamp01(_mockCompletionChancePerCheck);
                if (!shouldFinish)
                    continue;

                HandleProgressEvaluationResult(runtime.roleId, runtime.nodeId, completed: true, "mock_progress_listener");
                break; // 每轮最多推进一个角色，避免状态突变太快
            }
        }
    }

    /// <summary>
    /// 接入真实监听后，在收到后端判定时调用本方法。
    /// 当前阶段仅更新 Walking 前端状态，不立即落 JourneyState。
    /// </summary>
    public void HandleProgressEvaluationResult(string roleId, string nodeId, bool completed, string reason)
    {
        if (!completed || string.IsNullOrWhiteSpace(roleId))
            return;

        if (!_runtimeByRoleId.TryGetValue(roleId, out var runtime) || runtime == null)
            return;

        if (!string.Equals(runtime.nodeId, nodeId, StringComparison.Ordinal))
            return;

        runtime.frontendState = FrontendRoleState.FinishedWaitingClaim;
        if (runtime.view != null)
            runtime.view.SetVisualState(RoleActorView.VisualState.FinishedWaitingClaim, "finished_waiting_claim");

        Debug.Log($"[WalkingSceneController] role={roleId} node={nodeId} switched to FinishedWaitingClaim ({reason}).");
    }

    /// <summary>
    /// 用户点击“收获”后调用：
    /// 1) 将节点标记 completed
    /// 2) 领取奖励并回收角色到 Idle
    /// 3) 持久化并刷新 Walking 视图
    /// </summary>
    public void ClaimRoleReward(string roleId)
    {
        if (string.IsNullOrWhiteSpace(roleId))
            return;

        _state = JourneyManager.Instance.GetActiveJourney();
        if (_state == null)
            return;

        if (!_runtimeByRoleId.TryGetValue(roleId, out var runtime) || runtime == null)
            return;

        var node = JourneyQueryService.GetNodeById(_state, runtime.nodeId);
        var role = JourneyQueryService.GetRoleById(_state, roleId);
        if (node == null || role == null)
            return;

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (node.status != NodeStatus.completed)
        {
            var evidence = new Evidence
            {
                sourceRoleId = role.roleId,
                quote = "Walking Scene claim reward (phase-1 mock).",
                rule = "walking_claim_manual",
                confidence = 1f,
            };

            bool completed = JourneyMutationService.MarkLeafNodeCompleted(_state, node.nodeId, evidence, now);
            if (!completed)
            {
                Debug.LogWarning($"[WalkingSceneController] MarkLeafNodeCompleted failed: node={node.nodeId}");
                return;
            }
        }

        bool claimed = JourneyMutationService.ClaimCompletedRoleReward(_state, roleId, now + 1);
        if (!claimed)
        {
            Debug.LogWarning($"[WalkingSceneController] ClaimCompletedRoleReward failed: role={roleId}");
            return;
        }

        JourneyManager.Instance.SetActiveJourney(_state);
        JourneyManager.Instance.Save();

        LoadActorsFromJourney();
        StartProgressMonitoring();
    }

    private static RoleActorView.VisualState ToViewState(FrontendRoleState state)
    {
        return state == FrontendRoleState.FinishedWaitingClaim
            ? RoleActorView.VisualState.FinishedWaitingClaim
            : RoleActorView.VisualState.Working;
    }
}
