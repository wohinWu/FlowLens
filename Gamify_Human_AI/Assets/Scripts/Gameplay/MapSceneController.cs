using System;
using System.Collections;
using System.Collections.Generic;
using GamifyHumanAI.Data;
using GamifyHumanAI.Net;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// MapScene 流程控制器：
/// - 读取当前 JourneyState
/// - 渲染以 rootNodeId 为根的整棵 roadmap 树
/// - 响应节点点击/悬停并驱动详情弹窗
/// </summary>
public class MapSceneController : MonoBehaviour
{
    [Header("Node Rendering")]
    [SerializeField] private RectTransform _nodeContainer;
    [SerializeField] private HexNodeView _hexNodePrefab;
    [SerializeField] private int _maxDirectChildrenToDisplay = 3;
    [SerializeField] private bool _hideEmptyChildSlot = false;

    [Header("Layout")]
    [Tooltip("节点之间的基础间距。可在 Inspector 中手动调节。")]
    [SerializeField] private float _nodeSpacing = 180f;

    [Header("Map View Controls")]
    [SerializeField] private float _zoomStep = 0.1f;
    [SerializeField] private float _minZoom = 0.5f;
    [SerializeField] private float _maxZoom = 2.0f;
    [SerializeField] private float _panStep = 80f;
    [SerializeField] private float _initialZoom = 1.0f;

    [Header("Leaf Counter UI (Right Panel)")]
    [SerializeField] private TMP_Text _leafCountText;
    [SerializeField] private Text _legacyLeafCountText;

    [Header("Detail Panel")]
    [SerializeField] private NodeDetailPanelController _detailPanel;
    [SerializeField] private NodeActionPanelController _actionPanel;

    [Header("Backend")]
    [SerializeField] private bool _enableBackendActions = true;
    [SerializeField] private string _backendBaseUrl = "http://127.0.0.1:8000";
    [SerializeField] private int _nonRootExpandChildCount = 2;
    [SerializeField] private float _jobPollIntervalSeconds = 0.5f;
    [SerializeField] private int _maxJobPollCount = 20;
    [SerializeField] private string _defaultProgressEvaluationUrl = "https://chatgpt.com/";

    private JourneyState _state;
    private RoadmapNode _rootNode;
    private readonly List<HexNodeView> _spawnedNodeViews = new List<HexNodeView>();
    private readonly Dictionary<string, HexCoord> _nodeGridCoords = new Dictionary<string, HexCoord>(StringComparer.Ordinal);
    private float _currentZoom = 1.0f;
    private Vector2 _currentPanOffset = Vector2.zero;
    private readonly PythonHttpClient _httpClient = new PythonHttpClient();
    private bool _actionInProgress;
    private string _pendingActionNodeId;

    private void Start()
    {
        _state = JourneyManager.Instance.GetActiveJourney();
        if (_state == null)
        {
            Debug.LogWarning("[MapSceneController] Active JourneyState is null.");
            ClearSpawnedNodeViews();
            return;
        }

        _rootNode = JourneyQueryService.GetRootNode(_state);
        if (_rootNode == null)
        {
            Debug.LogWarning("[MapSceneController] Root node not found.");
            ClearSpawnedNodeViews();
            return;
        }

        if (_detailPanel != null)
            _detailPanel.Hide();

        _currentZoom = Mathf.Clamp(_initialZoom, _minZoom, _maxZoom);
        _currentPanOffset = Vector2.zero;
        ApplyViewTransform();
        _httpClient.BaseUrl = string.IsNullOrWhiteSpace(_backendBaseUrl) ? "http://127.0.0.1:8000" : _backendBaseUrl.Trim();

        BindPanelEvents();
        RefreshMap();
        SetLeafCountText("LEAVES: -");
    }

    public void RefreshMap()
    {
        _state = JourneyManager.Instance.GetActiveJourney();
        if (_state == null)
        {
            Debug.LogWarning("[MapSceneController] Cannot refresh map because active JourneyState is null.");
            ClearSpawnedNodeViews();
            return;
        }

        _rootNode = JourneyQueryService.GetRootNode(_state);
        if (_rootNode == null)
        {
            Debug.LogWarning("[MapSceneController] Cannot refresh map because root node is null.");
            ClearSpawnedNodeViews();
            return;
        }

        RenderMap();
    }

    private void BindPanelEvents()
    {
        if (_detailPanel != null)
        {
            _detailPanel.OnEditRequested -= HandleEditRequested;
            _detailPanel.OnDeleteRequested -= HandleDeleteRequested;
            _detailPanel.OnExpandRequested -= HandleExpandRequested;
            _detailPanel.OnCloseRequested -= HandlePanelClosed;

            _detailPanel.OnEditRequested += HandleEditRequested;
            _detailPanel.OnDeleteRequested += HandleDeleteRequested;
            _detailPanel.OnExpandRequested += HandleExpandRequested;
            _detailPanel.OnCloseRequested += HandlePanelClosed;
        }

        if (_actionPanel != null)
        {
            _actionPanel.OnEditSubmit -= HandleEditSubmit;
            _actionPanel.OnExpandSubmit -= HandleExpandSubmit;
            _actionPanel.OnDeleteConfirm -= HandleDeleteConfirm;
            _actionPanel.OnCancel -= HandleActionPanelCancel;

            _actionPanel.OnEditSubmit += HandleEditSubmit;
            _actionPanel.OnExpandSubmit += HandleExpandSubmit;
            _actionPanel.OnDeleteConfirm += HandleDeleteConfirm;
            _actionPanel.OnCancel += HandleActionPanelCancel;
            _actionPanel.Hide();
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _spawnedNodeViews.Count; i++)
        {
            UnbindNodeView(_spawnedNodeViews[i]);
        }

        if (_detailPanel != null)
        {
            _detailPanel.OnEditRequested -= HandleEditRequested;
            _detailPanel.OnDeleteRequested -= HandleDeleteRequested;
            _detailPanel.OnExpandRequested -= HandleExpandRequested;
            _detailPanel.OnCloseRequested -= HandlePanelClosed;
        }

        if (_actionPanel != null)
        {
            _actionPanel.OnEditSubmit -= HandleEditSubmit;
            _actionPanel.OnExpandSubmit -= HandleExpandSubmit;
            _actionPanel.OnDeleteConfirm -= HandleDeleteConfirm;
            _actionPanel.OnCancel -= HandleActionPanelCancel;
        }
    }

    private void RenderMap()
    {
        if (_nodeContainer == null)
        {
            Debug.LogWarning("[MapSceneController] Node container is not assigned.");
            return;
        }

        // 整图渲染入口：始终以 Journey 的 rootNodeId 为地图根，不受点击焦点影响。
        var entries = BuildTreeRenderEntries(_state, _rootNode);

        ClearSpawnedNodeViews();

        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry == null) continue;

            if (!entry.IsNode && _hideEmptyChildSlot)
                continue;

            var view = CreateNodeView(entry.Position);
            if (view == null)
                continue;

            if (entry.IsNode)
            {
                view.BindNode(
                    entry.Node.nodeId,
                    entry.Node.title,
                    ToSimpleTaskStatus(entry.Node.status),
                    interactable: true);
            }
            else
            {
                view.SetEmpty(hideWhenEmpty: false);
            }
        }
    }

    /// <summary>
    /// 构建整棵树的渲染条目（Hex 离散网格版）：
    /// 1) 所有节点先分配 axial 网格坐标（q, r）
    /// 2) 再统一转换到 anchoredPosition
    /// 3) 通过 _nodeGridCoords 缓存保证 RefreshMap 时坐标稳定
    /// </summary>
    private List<MapRenderEntry> BuildTreeRenderEntries(JourneyState state, RoadmapNode rootNode)
    {
        var entries = new List<MapRenderEntry>();
        if (state == null || rootNode == null)
            return entries;

        var nodeById = new Dictionary<string, RoadmapNode>(StringComparer.Ordinal);
        for (int i = 0; i < state.roadmap.Count; i++)
        {
            var n = state.roadmap[i];
            if (n == null || string.IsNullOrWhiteSpace(n.nodeId)) continue;
            if (!nodeById.ContainsKey(n.nodeId))
                nodeById.Add(n.nodeId, n);
        }

        // 仅保留当前 state 中仍存在的缓存坐标，保证刷新稳定。
        var persistedCoords = new Dictionary<string, HexCoord>(StringComparer.Ordinal);
        foreach (var kv in _nodeGridCoords)
        {
            if (nodeById.ContainsKey(kv.Key))
                persistedCoords[kv.Key] = kv.Value;
        }

        var assignedNodeIds = new HashSet<string>(StringComparer.Ordinal);
        var occupied = new HashSet<HexCoord>();
        var coords = new Dictionary<string, HexCoord>(StringComparer.Ordinal);

        // root 固定在中心。
        var rootCoord = new HexCoord(0, 0);
        coords[rootNode.nodeId] = rootCoord;
        assignedNodeIds.Add(rootNode.nodeId);
        occupied.Add(rootCoord);

        // 对 root 子树按父子关系离散布局。
        PlaceChildrenRecursive(
            state,
            rootNode,
            parentCoord: rootCoord,
            parentParentCoord: null,
            persistedCoords,
            coords,
            assignedNodeIds,
            occupied);

        // 兜底：不在 root 子树的孤立节点，放在远离主图区域的 hex 网格空位。
        var orphanSeed = new HexCoord(-4, 4);
        for (int i = 0; i < state.roadmap.Count; i++)
        {
            var node = state.roadmap[i];
            if (node == null || string.IsNullOrWhiteSpace(node.nodeId)) continue;
            if (assignedNodeIds.Contains(node.nodeId)) continue;

            HexCoord target = FindNearestAvailableCoord(orphanSeed, preferredDirection: 2, occupied);
            coords[node.nodeId] = target;
            assignedNodeIds.Add(node.nodeId);
            occupied.Add(target);
            orphanSeed = target + HexDirections[2];
        }

        _nodeGridCoords.Clear();
        foreach (var kv in coords)
            _nodeGridCoords[kv.Key] = kv.Value;

        if (coords.TryGetValue(rootNode.nodeId, out var rootPlacedCoord))
        {
            entries.Add(new MapRenderEntry
            {
                Node = rootNode,
                GridCoord = rootPlacedCoord,
                Position = HexToAnchoredPosition(rootPlacedCoord),
            });
        }

        for (int i = 0; i < state.roadmap.Count; i++)
        {
            var node = state.roadmap[i];
            if (node == null || string.IsNullOrWhiteSpace(node.nodeId)) continue;
            if (string.Equals(node.nodeId, rootNode.nodeId, StringComparison.Ordinal)) continue;
            if (!coords.TryGetValue(node.nodeId, out var coord)) continue;

            entries.Add(new MapRenderEntry
            {
                Node = node,
                GridCoord = coord,
                Position = HexToAnchoredPosition(coord),
            });
        }

        return entries;
    }

    private static readonly HexCoord[] HexDirections =
    {
        new HexCoord(0, -1),  // 0: Up
        new HexCoord(1, -1),  // 1: UpRight
        new HexCoord(1, 0),   // 2: DownRight
        new HexCoord(0, 1),   // 3: Down
        new HexCoord(-1, 1),  // 4: DownLeft
        new HexCoord(-1, 0),  // 5: UpLeft
    };

    // root 三个子节点的固定方向：上 / 左下 / 右下。
    private static readonly int[] RootChildPreferredDirections = { 0, 4, 2, 5, 1, 3 };

    // 非 root expand=2 时优先使用“外侧相邻”方向（相对父节点入射方向的左右两侧）。
    private static readonly int[] DirectionSearchOffsets = { 0, 1, -1, 2, -2, 3 };

    private void PlaceChildrenRecursive(
        JourneyState state,
        RoadmapNode parent,
        HexCoord parentCoord,
        HexCoord? parentParentCoord,
        Dictionary<string, HexCoord> persistedCoords,
        Dictionary<string, HexCoord> coords,
        HashSet<string> assignedNodeIds,
        HashSet<HexCoord> occupied)
    {
        if (parent == null || state == null)
            return;

        var children = JourneyQueryService.GetChildren(state, parent.nodeId);
        if (children == null || children.Count == 0)
            return;

        bool isRoot = string.Equals(parent.nodeId, state.rootNodeId, StringComparison.Ordinal);
        int incomingDir = -1;
        if (!isRoot && parentParentCoord.HasValue)
        {
            incomingDir = ResolveDirectionIndex(parentCoord - parentParentCoord.Value);
        }

        for (int i = 0; i < children.Count; i++)
        {
            var child = children[i];
            if (child == null || string.IsNullOrWhiteSpace(child.nodeId)) continue;
            if (assignedNodeIds.Contains(child.nodeId)) continue;

            HexCoord targetCoord;
            if (TryUsePersistedChildCoord(parentCoord, child.nodeId, persistedCoords, occupied, out targetCoord))
            {
                // 复用旧坐标，不让已有节点在 RefreshMap 时跳动。
            }
            else
            {
                int preferredDirection = ResolvePreferredDirectionForChild(isRoot, incomingDir, i);
                targetCoord = FindNearestAvailableCoord(parentCoord, preferredDirection, occupied);
            }

            coords[child.nodeId] = targetCoord;
            assignedNodeIds.Add(child.nodeId);
            occupied.Add(targetCoord);

            PlaceChildrenRecursive(
                state,
                child,
                targetCoord,
                parentCoord,
                persistedCoords,
                coords,
                assignedNodeIds,
                occupied);
        }
    }

    private bool TryUsePersistedChildCoord(
        HexCoord parentCoord,
        string childNodeId,
        Dictionary<string, HexCoord> persistedCoords,
        HashSet<HexCoord> occupied,
        out HexCoord coord)
    {
        coord = new HexCoord(0, 0);
        if (string.IsNullOrWhiteSpace(childNodeId)) return false;
        if (!persistedCoords.TryGetValue(childNodeId, out var persisted)) return false;
        if (occupied.Contains(persisted)) return false;

        // 子节点仍应与父节点保持 hex 邻接；否则放弃旧坐标并重新选位。
        if (HexDistance(parentCoord, persisted) != 1)
            return false;

        coord = persisted;
        return true;
    }

    private int ResolvePreferredDirectionForChild(bool isRoot, int incomingDir, int childIndex)
    {
        if (isRoot)
            return RootChildPreferredDirections[childIndex % RootChildPreferredDirections.Length];

        if (incomingDir >= 0)
        {
            // 非 root 的两个默认子节点优先落在入射方向的左右两侧（外侧邻位）。
            if (childIndex == 0) return WrapDirectionIndex(incomingDir - 1);
            if (childIndex == 1) return WrapDirectionIndex(incomingDir + 1);
            return WrapDirectionIndex(incomingDir + childIndex - 1);
        }

        return RootChildPreferredDirections[childIndex % RootChildPreferredDirections.Length];
    }

    private HexCoord FindNearestAvailableCoord(HexCoord center, int preferredDirection, HashSet<HexCoord> occupied)
    {
        int preferred = WrapDirectionIndex(preferredDirection);

        // 先尝试父节点周围 1-ring，优先“顺着首选方向及其相邻方向”找空位。
        for (int i = 0; i < DirectionSearchOffsets.Length; i++)
        {
            int dir = WrapDirectionIndex(preferred + DirectionSearchOffsets[i]);
            var candidate = center + HexDirections[dir];
            if (!occupied.Contains(candidate))
                return candidate;
        }

        // 若 1-ring 已占满，沿相邻方向向外顺延，寻找最近可用空位。
        for (int radius = 2; radius <= 8; radius++)
        {
            for (int i = 0; i < DirectionSearchOffsets.Length; i++)
            {
                int dir = WrapDirectionIndex(preferred + DirectionSearchOffsets[i]);
                var candidate = center + HexDirections[dir] * radius;
                if (!occupied.Contains(candidate))
                    return candidate;
            }
        }

        // 理论不会走到这里；兜底返回一个固定方向的远处网格位。
        return center + HexDirections[preferred] * 9;
    }

    private static int ResolveDirectionIndex(HexCoord delta)
    {
        for (int i = 0; i < HexDirections.Length; i++)
        {
            if (HexDirections[i].Equals(delta))
                return i;
        }

        return -1;
    }

    private static int WrapDirectionIndex(int value)
    {
        int result = value % 6;
        return result < 0 ? result + 6 : result;
    }

    private static int HexDistance(HexCoord a, HexCoord b)
    {
        int dq = Mathf.Abs(a.Q - b.Q);
        int dr = Mathf.Abs(a.R - b.R);
        int ds = Mathf.Abs((a.Q + a.R) - (b.Q + b.R));
        return (dq + dr + ds) / 2;
    }

    /// <summary>
    /// axial(q,r) -> UI anchoredPosition（flat-top）：
    /// x = size * 1.5 * q
    /// y = -size * sqrt(3) * (r + q/2)
    /// 这样方向映射满足：
    /// - Up:      (0, -1)
    /// - LeftDown:(-1, 1)
    /// - RightDown:(1, 0)
    /// </summary>
    private Vector2 HexToAnchoredPosition(HexCoord coord)
    {
        float x = _nodeSpacing * 1.5f * coord.Q;
        float y = -_nodeSpacing * 1.7320508f * (coord.R + coord.Q * 0.5f);
        return new Vector2(x, y);
    }

    private HexNodeView CreateNodeView(Vector2 anchoredPosition)
    {
        if (_hexNodePrefab == null)
        {
            Debug.LogWarning("[MapSceneController] Hex node prefab is not assigned.");
            return null;
        }

        var view = Instantiate(_hexNodePrefab, _nodeContainer);
        var rect = view.GetComponent<RectTransform>();
        if (rect != null)
            rect.anchoredPosition = anchoredPosition;

        BindNodeView(view);
        _spawnedNodeViews.Add(view);
        return view;
    }

    private void BindNodeView(HexNodeView view)
    {
        if (view == null) return;
        view.OnNodeClicked += HandleNodeClicked;
        view.OnNodeHoverEnter += HandleNodeHoverEnter;
        view.OnNodeHoverExit += HandleNodeHoverExit;
    }

    private void UnbindNodeView(HexNodeView view)
    {
        if (view == null) return;
        view.OnNodeClicked -= HandleNodeClicked;
        view.OnNodeHoverEnter -= HandleNodeHoverEnter;
        view.OnNodeHoverExit -= HandleNodeHoverExit;
    }

    private void HandleNodeClicked(string nodeId)
    {
        if (_detailPanel == null || _state == null) return;
        var node = JourneyQueryService.GetNodeById(_state, nodeId);
        if (node == null) return;
        _detailPanel.ShowNode(_state, node);
    }

    private void HandleNodeHoverEnter(string nodeId)
    {
        if (_state == null) return;
        var node = JourneyQueryService.GetNodeById(_state, nodeId);
        if (node == null)
        {
            SetLeafCountText("LEAVES: -");
            return;
        }

        SetLeafCountText($"LEAVES: {node.leafCount}");
    }

    private void HandleNodeHoverExit(string nodeId)
    {
        SetLeafCountText("LEAVES: -");
    }

    private void HandleEditRequested(string nodeId)
    {
        if (_actionInProgress || _actionPanel == null || _state == null) return;

        var node = JourneyQueryService.GetNodeById(_state, nodeId);
        if (node == null || !node.isLeaf) return;

        _pendingActionNodeId = nodeId;
        _actionPanel.ShowEdit(
            nodeId,
            node.title,
            node.description,
            _defaultProgressEvaluationUrl);
    }

    private void HandleDeleteRequested(string nodeId)
    {
        if (_actionInProgress || _actionPanel == null || _state == null) return;

        var node = JourneyQueryService.GetNodeById(_state, nodeId);
        if (node == null || !node.isLeaf) return;
        _pendingActionNodeId = nodeId;
        _actionPanel.ShowDeleteConfirm(nodeId, node.title);
    }

    private void HandleExpandRequested(string nodeId)
    {
        if (_actionInProgress || _actionPanel == null || _state == null) return;

        var node = JourneyQueryService.GetNodeById(_state, nodeId);
        if (node == null || !node.isLeaf) return;

        _pendingActionNodeId = nodeId;
        _actionPanel.ShowExpand(nodeId, node.description);
    }

    private void HandlePanelClosed()
    {
        // 保留空实现，后续可在这里恢复输入焦点等。
    }

    private void HandleActionPanelCancel()
    {
        if (_actionPanel != null)
            _actionPanel.Hide();
    }

    private void HandleEditSubmit(string nodeId, string newTitle, string newDescription, string progressUrl)
    {
        if (_actionInProgress)
            return;
        string targetNodeId = string.IsNullOrWhiteSpace(_pendingActionNodeId) ? nodeId : _pendingActionNodeId;
        StartCoroutine(EditLeafNodeFlow(targetNodeId, newTitle, newDescription, progressUrl));
    }

    private void HandleExpandSubmit(string nodeId, string rawDescription)
    {
        if (_actionInProgress)
            return;
        string targetNodeId = string.IsNullOrWhiteSpace(_pendingActionNodeId) ? nodeId : _pendingActionNodeId;
        StartCoroutine(ExpandNodeFlow(targetNodeId, rawDescription));
    }

    private void HandleDeleteConfirm(string nodeId)
    {
        if (_actionInProgress)
            return;
        string targetNodeId = string.IsNullOrWhiteSpace(_pendingActionNodeId) ? nodeId : _pendingActionNodeId;
        StartCoroutine(DeleteLeafNodeFlow(targetNodeId));
    }

    private IEnumerator EditLeafNodeFlow(string nodeId, string newTitle, string newDescription, string progressUrl)
    {
        _actionInProgress = true;
        if (_actionPanel != null) _actionPanel.SetInteractable(false);

        _state = JourneyManager.Instance.GetActiveJourney();
        if (_state == null)
        {
            FinishActionFlow();
            yield break;
        }

        if (string.IsNullOrWhiteSpace(newTitle) || string.IsNullOrWhiteSpace(newDescription))
        {
            Debug.LogWarning("[MapSceneController] Edit requires non-empty title and description.");
            FinishActionFlow();
            yield break;
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        bool edited = JourneyMutationService.EditLeafNode(_state, nodeId, newTitle, newDescription, now);
        if (!edited)
        {
            Debug.LogWarning($"[MapSceneController] Edit failed for node: {nodeId}");
            FinishActionFlow();
            yield break;
        }

        if (_enableBackendActions)
            yield return TryCreateProgressEvaluationJob(nodeId);

        JourneyManager.Instance.SetActiveJourney(_state);
        JourneyManager.Instance.Save();
        RefreshMap();

        if (_detailPanel != null)
        {
            var node = JourneyQueryService.GetNodeById(_state, nodeId);
            if (node != null)
                _detailPanel.ShowNode(_state, node);
        }

        FinishActionFlow();
    }

    private IEnumerator ExpandNodeFlow(string nodeId, string rawDescription)
    {
        _actionInProgress = true;
        if (_actionPanel != null) _actionPanel.SetInteractable(false);

        _state = JourneyManager.Instance.GetActiveJourney();
        var node = _state != null ? JourneyQueryService.GetNodeById(_state, nodeId) : null;
        if (_state == null || node == null || !node.isLeaf)
        {
            FinishActionFlow();
            yield break;
        }

        int targetCount = string.Equals(node.nodeId, _state.rootNodeId, StringComparison.Ordinal)
            ? 3
            : Mathf.Max(1, _nonRootExpandChildCount);

        List<DecomposedSubtask> subtasks = null;
        if (_enableBackendActions)
        {
            bool finished = false;
            yield return RequestTaskDecomposition(
                _state,
                node,
                _state.name,
                _state.goal,
                _state.roles,
                rawDescription,
                targetCount,
                result =>
                {
                    subtasks = result;
                    finished = true;
                });

            if (!finished)
                Debug.LogWarning("[MapSceneController] Expand decomposition request ended unexpectedly.");
        }

        subtasks = NormalizeSubtasks(subtasks, rawDescription, targetCount);
        var childDrafts = new List<JourneyMutationService.ChildDraft>(subtasks.Count);
        for (int i = 0; i < subtasks.Count; i++)
        {
            var item = subtasks[i];
            string description = string.IsNullOrWhiteSpace(item.rationale)
                ? item.description
                : $"{item.description}\n\n拆分理由：{item.rationale}";

            childDrafts.Add(new JourneyMutationService.ChildDraft
            {
                title = item.title,
                description = description
            });
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var addedChildren = JourneyMutationService.ExpandLeafNodeToChildren(_state, node.nodeId, childDrafts, now);
        if (addedChildren.Count != childDrafts.Count)
        {
            Debug.LogWarning($"[MapSceneController] Expand added {addedChildren.Count}/{childDrafts.Count} children for node: {node.nodeId}");
        }

        JourneyManager.Instance.SetActiveJourney(_state);
        JourneyManager.Instance.Save();
        RefreshMap();
        if (_detailPanel != null) _detailPanel.Hide();

        FinishActionFlow();
    }

    private IEnumerator DeleteLeafNodeFlow(string nodeId)
    {
        _actionInProgress = true;
        if (_actionPanel != null) _actionPanel.SetInteractable(false);

        _state = JourneyManager.Instance.GetActiveJourney();
        if (_state == null)
        {
            FinishActionFlow();
            yield break;
        }

        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var node = JourneyQueryService.GetNodeById(_state, nodeId);
        bool deleted = JourneyMutationService.DeleteLeafNode(_state, nodeId, now);
        if (!deleted)
            Debug.LogWarning($"[MapSceneController] Delete failed for node: {nodeId}");

        JourneyManager.Instance.SetActiveJourney(_state);
        JourneyManager.Instance.Save();
        RefreshMap();
        if (_detailPanel != null) _detailPanel.Hide();

        FinishActionFlow();
        yield break;
    }

    private void FinishActionFlow()
    {
        _actionInProgress = false;
        _pendingActionNodeId = null;
        if (_actionPanel != null)
        {
            _actionPanel.SetInteractable(true);
            _actionPanel.Hide();
        }
    }

    private IEnumerator TryCreateProgressEvaluationJob(string nodeId)
    {
        var node = JourneyQueryService.GetNodeById(_state, nodeId);
        if (node == null)
            yield break;

        var role = !string.IsNullOrWhiteSpace(node.assignedRoleId)
            ? JourneyQueryService.GetRoleById(_state, node.assignedRoleId)
            : null;

        var request = new ProgressEvaluationJobRequestDto
        {
            request_id = $"req_progress_{Guid.NewGuid().ToString("N").Substring(0, 10)}",
            journey_id = _state.journeyId,
            node = new ProgressNodeDto
            {
                node_id = node.nodeId,
                title = node.title,
                description = node.description ?? string.Empty,
                status = node.status.ToString(),
                assigned_role_id = role != null ? role.roleId : null,
            },
            role = new ProgressRoleDto
            {
                role_id = role != null ? role.roleId : "role_unassigned",
                name = role != null ? role.name : "Unassigned",
            },
            conversation_window = new ConversationWindowDto
            {
                window_id = "playwright_chat_window_01",
                captured_at = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                messages = new List<ConversationMessageDto>(),
            },
            rules = new ProgressRulesDto
            {
                min_confidence_to_mark_progress = 0.65f,
                min_confidence_to_mark_completion = 0.85f,
                language = "zh-CN",
            }
        };

        string json = JsonConvert.SerializeObject(request);
        bool ok = false;
        string body = string.Empty;
        yield return _httpClient.PostProgressEvaluationJob(json, (success, response) =>
        {
            ok = success;
            body = response ?? string.Empty;
        });

        if (!ok)
            Debug.LogWarning($"[MapSceneController] Progress-evaluation job create failed: {body}");
    }

    private IEnumerator RequestTaskDecomposition(
        JourneyState state,
        RoadmapNode parentNode,
        string journeyName,
        string goal,
        List<Role> roles,
        string rawDescription,
        int targetCount,
        Action<List<DecomposedSubtask>> callback)
    {
        var request = new TaskDecompositionJobRequestDto
        {
            request_id = $"req_task_decomposition_{Guid.NewGuid().ToString("N").Substring(0, 10)}",
            journey_id = state.journeyId,
            parent_node_id = parentNode.nodeId,
            context = new TaskDecompositionContextDto
            {
                journey_name = journeyName,
                journey_goal = goal,
                parent_node_title = parentNode.title,
                parent_node_description = parentNode.description ?? string.Empty,
                existing_sibling_titles = new List<string>(),
                available_roles = BuildAvailableRoles(roles),
            },
            user_input = new TaskDecompositionUserInputDto
            {
                raw_description = string.IsNullOrWhiteSpace(rawDescription) ? parentNode.description : rawDescription,
            },
            constraints = new TaskDecompositionConstraintsDto
            {
                target_subtask_count_min = targetCount,
                target_subtask_count_max = targetCount,
                language = "zh-CN",
            }
        };

        string requestJson = JsonConvert.SerializeObject(request);
        bool accepted = false;
        string acceptedBody = string.Empty;

        yield return _httpClient.PostTaskDecompositionJob(requestJson, (ok, body) =>
        {
            accepted = ok;
            acceptedBody = body ?? string.Empty;
        });

        if (!accepted)
        {
            Debug.LogWarning($"[MapSceneController] Task decomposition job create failed: {acceptedBody}");
            callback?.Invoke(null);
            yield break;
        }

        TaskJobAcceptedResponseDto acceptedResponse = null;
        try
        {
            acceptedResponse = JsonConvert.DeserializeObject<TaskJobAcceptedResponseDto>(acceptedBody);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[MapSceneController] Task decomposition accepted parse failed: {ex.Message}");
        }

        if (acceptedResponse == null || string.IsNullOrWhiteSpace(acceptedResponse.job_id))
        {
            callback?.Invoke(null);
            yield break;
        }

        for (int i = 0; i < _maxJobPollCount; i++)
        {
            bool queryOk = false;
            string queryBody = string.Empty;
            yield return _httpClient.GetAgentJob(acceptedResponse.job_id, (ok, body) =>
            {
                queryOk = ok;
                queryBody = body ?? string.Empty;
            });

            if (!queryOk)
            {
                Debug.LogWarning($"[MapSceneController] Task decomposition job query failed: {queryBody}");
                callback?.Invoke(null);
                yield break;
            }

            TaskJobStatusResponseDto status = null;
            try
            {
                status = JsonConvert.DeserializeObject<TaskJobStatusResponseDto>(queryBody);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MapSceneController] Task decomposition status parse failed: {ex.Message}");
                callback?.Invoke(null);
                yield break;
            }

            if (status == null)
            {
                callback?.Invoke(null);
                yield break;
            }

            if (string.Equals(status.status, "succeeded", StringComparison.OrdinalIgnoreCase))
            {
                callback?.Invoke(status.result != null ? status.result.suggested_subtasks : null);
                yield break;
            }

            if (string.Equals(status.status, "failed", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("[MapSceneController] Task decomposition job failed.");
                callback?.Invoke(null);
                yield break;
            }

            yield return new WaitForSeconds(_jobPollIntervalSeconds);
        }

        Debug.LogWarning("[MapSceneController] Task decomposition job timed out.");
        callback?.Invoke(null);
    }

    private List<DecomposedSubtask> NormalizeSubtasks(List<DecomposedSubtask> subtasks, string rawDescription, int targetCount)
    {
        var normalized = new List<DecomposedSubtask>();
        if (subtasks != null)
        {
            for (int i = 0; i < subtasks.Count && normalized.Count < targetCount; i++)
            {
                var item = subtasks[i];
                if (item == null) continue;
                if (string.IsNullOrWhiteSpace(item.title) || string.IsNullOrWhiteSpace(item.description)) continue;
                normalized.Add(item);
            }
        }

        while (normalized.Count < targetCount)
        {
            int idx = normalized.Count + 1;
            normalized.Add(new DecomposedSubtask
            {
                title = $"子任务 {idx}",
                description = $"围绕“{rawDescription}”补充第 {idx} 个子任务。",
                rationale = "后端拆分结果不足，已自动补齐。",
            });
        }

        return normalized;
    }

    private List<AvailableRoleDto> BuildAvailableRoles(List<Role> roles)
    {
        var availableRoles = new List<AvailableRoleDto>();
        if (roles == null) return availableRoles;

        for (int i = 0; i < roles.Count; i++)
        {
            var role = roles[i];
            if (role == null || string.IsNullOrWhiteSpace(role.roleId)) continue;
            availableRoles.Add(new AvailableRoleDto
            {
                role_id = role.roleId,
                name = string.IsNullOrWhiteSpace(role.name) ? $"Role-{i + 1}" : role.name,
            });
        }

        return availableRoles;
    }

    private void ClearSpawnedNodeViews()
    {
        for (int i = 0; i < _spawnedNodeViews.Count; i++)
        {
            var view = _spawnedNodeViews[i];
            if (view == null) continue;

            UnbindNodeView(view);
            Destroy(view.gameObject);
        }
        _spawnedNodeViews.Clear();
    }

    private void SetLeafCountText(string value)
    {
        if (_leafCountText != null) _leafCountText.text = value;
        if (_legacyLeafCountText != null) _legacyLeafCountText.text = value;
    }

    public void ZoomIn()
    {
        _currentZoom = Mathf.Clamp(_currentZoom + _zoomStep, _minZoom, _maxZoom);
        ApplyViewTransform();
    }

    public void ZoomOut()
    {
        _currentZoom = Mathf.Clamp(_currentZoom - _zoomStep, _minZoom, _maxZoom);
        ApplyViewTransform();
    }

    public void PanUp()
    {
        _currentPanOffset += new Vector2(0f, _panStep);
        ApplyViewTransform();
    }

    public void PanDown()
    {
        _currentPanOffset += new Vector2(0f, -_panStep);
        ApplyViewTransform();
    }

    public void PanLeft()
    {
        _currentPanOffset += new Vector2(-_panStep, 0f);
        ApplyViewTransform();
    }

    public void PanRight()
    {
        _currentPanOffset += new Vector2(_panStep, 0f);
        ApplyViewTransform();
    }

    public void ResetView()
    {
        _currentZoom = Mathf.Clamp(_initialZoom, _minZoom, _maxZoom);
        _currentPanOffset = Vector2.zero;
        ApplyViewTransform();
    }

    public void RefreshLayout()
    {
        RefreshMap();
    }

    private void ApplyViewTransform()
    {
        if (_nodeContainer == null)
            return;

        _nodeContainer.localScale = Vector3.one * _currentZoom;
        _nodeContainer.anchoredPosition = _currentPanOffset;
    }

    private static string ToSimpleTaskStatus(NodeStatus status)
    {
        // 需求中展示 todo/done：将 completed 视为 done，其余视为 todo。
        return status == NodeStatus.completed ? "done" : "todo";
    }

    private class MapRenderEntry
    {
        public RoadmapNode Node;
        public HexCoord GridCoord;
        public Vector2 Position;
        public bool IsNode => Node != null;
    }

    private readonly struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Q;
        public readonly int R;

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public bool Equals(HexCoord other) => Q == other.Q && R == other.R;
        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);
        public override int GetHashCode() => (Q * 397) ^ R;

        public static HexCoord operator +(HexCoord a, HexCoord b) => new HexCoord(a.Q + b.Q, a.R + b.R);
        public static HexCoord operator -(HexCoord a, HexCoord b) => new HexCoord(a.Q - b.Q, a.R - b.R);
        public static HexCoord operator *(HexCoord a, int k) => new HexCoord(a.Q * k, a.R * k);
    }

    [Serializable]
    private class AvailableRoleDto
    {
        public string role_id;
        public string name;
    }

    [Serializable]
    private class TaskDecompositionContextDto
    {
        public string journey_name;
        public string journey_goal;
        public string parent_node_title;
        public string parent_node_description;
        public List<string> existing_sibling_titles;
        public List<AvailableRoleDto> available_roles;
    }

    [Serializable]
    private class TaskDecompositionUserInputDto
    {
        public string raw_description;
    }

    [Serializable]
    private class TaskDecompositionConstraintsDto
    {
        public int target_subtask_count_min;
        public int target_subtask_count_max;
        public string language;
    }

    [Serializable]
    private class TaskDecompositionJobRequestDto
    {
        public string request_id;
        public string journey_id;
        public string parent_node_id;
        public TaskDecompositionContextDto context;
        public TaskDecompositionUserInputDto user_input;
        public TaskDecompositionConstraintsDto constraints;
    }

    [Serializable]
    private class TaskJobAcceptedResponseDto
    {
        public string job_id;
    }

    [Serializable]
    private class DecomposedSubtask
    {
        public string title;
        public string description;
        public string rationale;
    }

    [Serializable]
    private class TaskDecompositionResultDto
    {
        public List<DecomposedSubtask> suggested_subtasks;
    }

    [Serializable]
    private class TaskJobStatusResponseDto
    {
        public string status;
        public TaskDecompositionResultDto result;
    }

    [Serializable]
    private class ProgressNodeDto
    {
        public string node_id;
        public string title;
        public string description;
        public string status;
        public string assigned_role_id;
    }

    [Serializable]
    private class ProgressRoleDto
    {
        public string role_id;
        public string name;
    }

    [Serializable]
    private class ConversationMessageDto
    {
        public string message_id;
        public string speaker;
        public string text;
        public long timestamp;
    }

    [Serializable]
    private class ConversationWindowDto
    {
        public string window_id;
        public long captured_at;
        public List<ConversationMessageDto> messages;
    }

    [Serializable]
    private class ProgressRulesDto
    {
        public float min_confidence_to_mark_progress;
        public float min_confidence_to_mark_completion;
        public string language;
    }

    [Serializable]
    private class ProgressEvaluationJobRequestDto
    {
        public string request_id;
        public string journey_id;
        public ProgressNodeDto node;
        public ProgressRoleDto role;
        public ConversationWindowDto conversation_window;
        public ProgressRulesDto rules;
    }
}
