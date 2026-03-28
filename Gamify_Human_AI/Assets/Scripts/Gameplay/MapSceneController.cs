using System.Collections.Generic;
using GamifyHumanAI.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// MapScene 流程控制器：
/// - 读取当前 JourneyState
/// - 渲染 root + 3 个直接子节点的最小地图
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

    private JourneyState _state;
    private RoadmapNode _rootNode;
    private readonly List<HexNodeView> _spawnedNodeViews = new List<HexNodeView>();
    private float _currentZoom = 1.0f;
    private Vector2 _currentPanOffset = Vector2.zero;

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
    }

    private void RenderMap()
    {
        if (_nodeContainer == null)
        {
            Debug.LogWarning("[MapSceneController] Node container is not assigned.");
            return;
        }

        var children = JourneyQueryService.GetChildren(_state, _rootNode.nodeId);
        var entries = BuildRenderEntries(_rootNode, children);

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

    private List<MapRenderEntry> BuildRenderEntries(RoadmapNode rootNode, List<RoadmapNode> children)
    {
        var entries = new List<MapRenderEntry>();
        entries.Add(new MapRenderEntry
        {
            Node = rootNode,
            Position = GetRootPosition(),
        });

        int maxChildren = Mathf.Max(0, _maxDirectChildrenToDisplay);
        for (int i = 0; i < maxChildren; i++)
        {
            RoadmapNode child = children != null && i < children.Count ? children[i] : null;
            entries.Add(new MapRenderEntry
            {
                Node = child,
                Position = GetChildPosition(i, maxChildren),
            });
        }

        return entries;
    }

    private Vector2 GetRootPosition() => Vector2.zero;

    private Vector2 GetChildPosition(int childIndex, int totalChildSlots)
    {
        if (totalChildSlots <= 0)
            return Vector2.zero;

        // 当前最小布局：最多 3 个邻接子节点。
        // 后续如需扩展更多节点/层级，只需替换这里的布局函数。
        float[] angles = { 30f, 150f, 270f };
        float angle = childIndex < angles.Length
            ? angles[childIndex]
            : 360f * childIndex / totalChildSlots;

        float rad = Mathf.Deg2Rad * angle;
        return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * _nodeSpacing;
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
        Debug.Log($"[MapSceneController] Edit requested for node: {nodeId}");
    }

    private void HandleDeleteRequested(string nodeId)
    {
        Debug.Log($"[MapSceneController] Delete requested for node: {nodeId}");
    }

    private void HandleExpandRequested(string nodeId)
    {
        Debug.Log($"[MapSceneController] Expand requested for node: {nodeId}");
    }

    private void HandlePanelClosed()
    {
        // 保留空实现，后续可在这里恢复输入焦点等。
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
        public Vector2 Position;
        public bool IsNode => Node != null;
    }
}
