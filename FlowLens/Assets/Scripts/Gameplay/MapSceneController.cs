using System;
using System.Collections;
using System.Collections.Generic;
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
    /// 观察地图场景控制器：以 root 为中心渲染六边形 observation 树，
    /// 处理节点点击/详情/编辑/拆分/删除/绑定/进入望远镜，及报告徽标。
    /// </summary>
    public class MapSceneController : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _footerText;
        [SerializeField] private TMP_Text _emptyHint;

        [Header("Map")]
        [SerializeField] private RectTransform _nodeContainer;
        [SerializeField] private HexPointView _hexPrefab;
        [SerializeField] private Vector2 _spacing = new Vector2(180f, 150f);
        [SerializeField] private float _minZoom = 0.4f;
        [SerializeField] private float _maxZoom = 2.0f;
        [SerializeField] private float _zoomStep = 0.1f;

        [Header("Panels")]
        [SerializeField] private PointDetailPanel _detailPanel;
        [SerializeField] private NodeActionPanel _actionPanel;
        [SerializeField] private LinkWorkThreadPanel _linkPanel;
        [SerializeField] private ReportTimelinePanel _reportPanel;

        [Header("Toolbar")]
        [SerializeField] private Button _reportButton;
        [SerializeField] private TMP_Text _reportBadge;
        [SerializeField] private Button _journalButton;
        [SerializeField] private Button _resetViewButton;

        [Header("Backend")]
        [SerializeField] private string _backendBaseUrl = "http://127.0.0.1:8000";

        private readonly FlowLensHttpClient _http = new FlowLensHttpClient();
        private readonly List<HexPointView> _spawned = new List<HexPointView>();
        private static readonly Vector2Int[] HexDirs =
        {
            new Vector2Int(1, 0), new Vector2Int(1, -1), new Vector2Int(0, -1),
            new Vector2Int(-1, 0), new Vector2Int(-1, 1), new Vector2Int(0, 1),
        };

        private bool _busy;

        private void Awake()
        {
            _http.BaseUrl = string.IsNullOrWhiteSpace(_backendBaseUrl) ? "http://127.0.0.1:8000" : _backendBaseUrl.Trim();
            WorkspaceManager.Initialize();

            if (_reportButton != null) _reportButton.onClick.AddListener(OnClickReports);
            if (_journalButton != null) _journalButton.onClick.AddListener(() => SceneFlowManager.Instance.LoadJournalScene());
            if (_resetViewButton != null) _resetViewButton.onClick.AddListener(ResetView);

            WorkspaceManager.Instance.OnWorkspaceChanged += HandleWorkspaceChanged;
            WorkspaceManager.Instance.OnReportsChanged += HandleReportsChanged;

            WireDetailPanel();
            WireActionPanel();
            WireReportPanel();
        }

        private void OnDestroy()
        {
            if (WorkspaceManager.Instance != null)
            {
                WorkspaceManager.Instance.OnWorkspaceChanged -= HandleWorkspaceChanged;
                WorkspaceManager.Instance.OnReportsChanged -= HandleReportsChanged;
            }
        }

        private void Start()
        {
            if (_titleText != null) _titleText.text = UiStrings.MapTitle;
            if (_footerText != null) _footerText.text = UiStrings.MapFooter;
            if (_detailPanel != null) _detailPanel.Hide();
            if (_actionPanel != null) _actionPanel.Hide();
            if (_linkPanel != null) _linkPanel.Hide();
            if (_reportPanel != null) _reportPanel.Hide();

            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            if (state == null)
            {
                Debug.LogWarning("[MapSceneController] no active workspace.");
                ShowEmpty(true);
                return;
            }
            RenderMap(state);
            UpdateReportBadge(state);
        }

        // ── 渲染 ─────────────────────────────────────────────

        private void RenderMap(WorkspaceState state)
        {
            ClearSpawned();
            if (state == null || _hexPrefab == null || _nodeContainer == null) { ShowEmpty(true); return; }

            var positions = ComputeLayout(state);
            ShowEmpty(positions.Count == 0);

            foreach (var kv in positions)
            {
                var node = WorkspaceQueryService.GetNodeById(state, kv.Key);
                if (node == null) continue;

                var view = Instantiate(_hexPrefab, _nodeContainer);
                var rt = view.transform as RectTransform;
                if (rt != null) rt.anchoredPosition = kv.Value;
                // 节点上仅展示精炼后的短标题（完整标题在悬停/详情面板展示）
                view.Bind(node.nodeId, TitleUtils.Summarize(node.title), node.status, node.isLeaf, node.isSuggested);
                view.OnClicked = HandleNodeClicked;
                view.OnHoverEnter = HandleNodeHover;
                view.OnHoverExit = _ => { if (_footerText != null) _footerText.text = UiStrings.MapFooter; };
                _spawned.Add(view);
            }
        }

        private Dictionary<string, Vector2> ComputeLayout(WorkspaceState state)
        {
            var result = new Dictionary<string, Vector2>(StringComparer.Ordinal);
            var root = WorkspaceQueryService.GetRootNode(state);
            if (root == null) return result;

            var axial = new Dictionary<string, Vector2Int>(StringComparer.Ordinal);
            var occupied = new HashSet<Vector2Int>();

            axial[root.nodeId] = Vector2Int.zero;
            occupied.Add(Vector2Int.zero);

            var queue = new Queue<string>();
            queue.Enqueue(root.nodeId);
            while (queue.Count > 0)
            {
                string id = queue.Dequeue();
                var node = WorkspaceQueryService.GetNodeById(state, id);
                if (node == null || node.childrenIds == null) continue;
                Vector2Int center = axial[id];

                foreach (var childId in node.childrenIds)
                {
                    var child = WorkspaceQueryService.GetNodeById(state, childId);
                    if (child == null) continue;
                    Vector2Int cell = FindFreeCell(center, occupied);
                    axial[childId] = cell;
                    occupied.Add(cell);
                    queue.Enqueue(childId);
                }
            }

            foreach (var kv in axial)
                result[kv.Key] = AxialToPixel(kv.Value);
            return result;
        }

        private Vector2Int FindFreeCell(Vector2Int center, HashSet<Vector2Int> occupied)
        {
            for (int radius = 1; radius < 64; radius++)
            {
                Vector2Int cur = center + HexDirs[4] * radius;
                for (int side = 0; side < 6; side++)
                {
                    for (int step = 0; step < radius; step++)
                    {
                        if (!occupied.Contains(cur)) return cur;
                        cur += HexDirs[side];
                    }
                }
            }
            return center + new Vector2Int(occupied.Count, 0);
        }

        private Vector2 AxialToPixel(Vector2Int axial)
        {
            float x = _spacing.x * (axial.x + axial.y * 0.5f);
            float y = -_spacing.y * axial.y;
            return new Vector2(x, y);
        }

        private void ShowEmpty(bool empty)
        {
            if (_emptyHint != null)
            {
                _emptyHint.gameObject.SetActive(empty);
                _emptyHint.text = UiStrings.MapEmpty;
            }
        }

        private void ClearSpawned()
        {
            for (int i = 0; i < _spawned.Count; i++)
                if (_spawned[i] != null) Destroy(_spawned[i].gameObject);
            _spawned.Clear();
        }

        // ── 节点交互 ─────────────────────────────────────────

        private void HandleNodeClicked(string nodeId)
        {
            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (node == null || _detailPanel == null) return;
            _detailPanel.ShowNode(node);
        }

        private void HandleNodeHover(string nodeId)
        {
            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (node == null || _footerText == null) return;
            _footerText.text = node.isLeaf && node.HasAssignee
                ? UiStrings.NodeOpenTelescopeHint
                : $"{node.title} · 叶子数 {node.leafCount}";
        }

        private void WireDetailPanel()
        {
            if (_detailPanel == null) return;
            // 标题/描述内联编辑：直接落库；标题为空时 EditLeaf 返回 false，内联控件会回滚显示
            _detailPanel.OnTitleCommit = (id, title) => WorkspaceManager.Instance.EditLeaf(id, title, GetDesc(id));
            _detailPanel.OnDescCommit = (id, desc) => WorkspaceManager.Instance.EditLeaf(id, GetTitle(id), desc);
            _detailPanel.OnExpand = id => _actionPanel?.ShowExpand(id, GetDesc(id));
            _detailPanel.OnDelete = id => _actionPanel?.ShowDelete(id, GetTitle(id));
            _detailPanel.OnLink = HandleLink;
            _detailPanel.OnEnterTelescope = HandleEnterTelescope;
            _detailPanel.OnClose = () => { };
        }

        private void WireActionPanel()
        {
            if (_actionPanel == null) return;
            _actionPanel.OnRenameSubmit = (id, title) =>
            {
                WorkspaceManager.Instance.EditLeaf(id, title, GetDesc(id));
                _actionPanel.Hide();
            };
            _actionPanel.OnEditSubmit = (id, title, desc) =>
            {
                WorkspaceManager.Instance.EditLeaf(id, title, desc);
                _actionPanel.Hide();
            };
            _actionPanel.OnDeleteConfirm = id =>
            {
                WorkspaceManager.Instance.DeleteLeaf(id);
                _actionPanel.Hide();
                _detailPanel?.Hide();
            };
            _actionPanel.OnExpandSubmit = (id, hint) =>
            {
                _actionPanel.Hide();
                StartCoroutine(ExpandFlow(id, hint));
            };
            _actionPanel.OnCancel = () => { };
        }

        private void WireReportPanel()
        {
            if (_reportPanel == null) return;
            // 报告卡「查看节点」：关闭报告面板并打开该节点详情。
            _reportPanel.OnViewNode = nodeId =>
            {
                _reportPanel.Hide();
                HandleNodeClicked(nodeId);
            };
            // 确认完成 / 删除并停止观察：注销后端 watcher（节点 assignee 已在数据层清空）。
            _reportPanel.OnObservationStopped = HandleStopObservation;
        }

        private void HandleStopObservation(string nodeId)
        {
            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            if (state == null || string.IsNullOrEmpty(nodeId)) return;
            var dto = new FlowLensUnregisterRequestDto { workspace_id = state.workspaceId, node_id = nodeId };
            StartCoroutine(_http.UnregisterFolder(JsonConvert.SerializeObject(dto), (ok, body) =>
            {
                if (!ok) Debug.LogWarning("[MapSceneController] unregister watcher failed: " + body);
            }));
        }

        private void HandleLink(string nodeId)
        {
            _detailPanel?.Hide();
            if (_linkPanel != null) _linkPanel.Show(nodeId);
            else Debug.LogWarning("[MapSceneController] LinkWorkThreadPanel not assigned.");
        }

        private void HandleEnterTelescope(string nodeId)
        {
            SessionContext.SelectedNodeId = nodeId;
            SceneFlowManager.Instance.LoadTelescopeScene();
        }

        // ── Expand（调用后端拆分；失败兜底）──────────────────

        private IEnumerator ExpandFlow(string nodeId, string hint)
        {
            if (_busy) yield break;
            _busy = true;

            var state = WorkspaceManager.Instance.GetActiveWorkspace();
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (node == null) { _busy = false; yield break; }

            string goal = string.IsNullOrWhiteSpace(hint) ? (node.description ?? node.title) : hint;
            List<WorkspaceMutationService.ChildDraft> drafts = null;

            var dto = new GeneratePointsRequestDto
            {
                workspace_id = state.workspaceId,
                title = node.title,
                goal = goal,
                target_count_min = 2,
                target_count_max = 4,
            };

            bool accepted = false; string body = string.Empty;
            yield return _http.GeneratePoints(JsonConvert.SerializeObject(dto), (ok, b) => { accepted = ok; body = b ?? string.Empty; });

            if (accepted)
            {
                JobAcceptedDto acc = null;
                try { acc = JsonConvert.DeserializeObject<JobAcceptedDto>(body); } catch { }
                if (acc != null && !string.IsNullOrWhiteSpace(acc.job_id))
                {
                    for (int i = 0; i < 30 && drafts == null; i++)
                    {
                        bool qok = false; string qbody = string.Empty;
                        yield return _http.GetJob(acc.job_id, (ok, b) => { qok = ok; qbody = b ?? string.Empty; });
                        if (!qok) break;
                        JobStatusDto status = null;
                        try { status = JsonConvert.DeserializeObject<JobStatusDto>(qbody); } catch { break; }
                        if (status == null) break;

                        if (string.Equals(status.status, "succeeded", StringComparison.OrdinalIgnoreCase))
                        {
                            drafts = new List<WorkspaceMutationService.ChildDraft>();
                            var subs = status.result?.suggested_subtasks;
                            if (subs != null)
                                foreach (var s in subs)
                                    if (s != null && !string.IsNullOrWhiteSpace(s.title))
                                        drafts.Add(new WorkspaceMutationService.ChildDraft { title = s.title, description = s.description });
                            break;
                        }
                        if (string.Equals(status.status, "failed", StringComparison.OrdinalIgnoreCase)) break;
                        yield return new WaitForSeconds(0.5f);
                    }
                }
            }

            if (drafts == null || drafts.Count == 0)
            {
                drafts = new List<WorkspaceMutationService.ChildDraft>
                {
                    new WorkspaceMutationService.ChildDraft { title = node.title + " · 步骤 1", description = goal },
                    new WorkspaceMutationService.ChildDraft { title = node.title + " · 步骤 2", description = goal },
                };
            }

            WorkspaceManager.Instance.ExpandLeaf(nodeId, drafts);
            _detailPanel?.Hide();
            _busy = false;
        }

        // ── 报告 ─────────────────────────────────────────────

        private void OnClickReports()
        {
            if (_reportPanel != null) _reportPanel.Show();
            else Debug.LogWarning("[MapSceneController] ReportTimelinePanel not assigned.");
        }

        private void HandleWorkspaceChanged(WorkspaceState state)
        {
            if (state == null) return;
            RenderMap(state);
        }

        private void HandleReportsChanged(WorkspaceState state) => UpdateReportBadge(state);

        private void UpdateReportBadge(WorkspaceState state)
        {
            if (_reportBadge == null) return;
            int pending = state != null ? WorkspaceQueryService.GetPendingReports(state).Count : 0;
            _reportBadge.text = pending > 0 ? pending.ToString() : string.Empty;
            _reportBadge.gameObject.SetActive(pending > 0);
        }

        // ── 视图操作 ─────────────────────────────────────────

        private void Update()
        {
            if (_nodeContainer == null) return;

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float scale = Mathf.Clamp(_nodeContainer.localScale.x + scroll * _zoomStep, _minZoom, _maxZoom);
                _nodeContainer.localScale = new Vector3(scale, scale, 1f);
            }

            if (Input.GetMouseButton(2))
            {
                Vector2 delta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12f;
                _nodeContainer.anchoredPosition += delta;
            }
        }

        private void ResetView()
        {
            if (_nodeContainer == null) return;
            _nodeContainer.localScale = Vector3.one;
            _nodeContainer.anchoredPosition = Vector2.zero;
        }

        // ── 工具 ─────────────────────────────────────────────

        private string GetTitle(string nodeId)
        {
            var node = WorkspaceQueryService.GetNodeById(WorkspaceManager.Instance.GetActiveWorkspace(), nodeId);
            return node != null ? node.title : string.Empty;
        }

        private string GetDesc(string nodeId)
        {
            var node = WorkspaceQueryService.GetNodeById(WorkspaceManager.Instance.GetActiveWorkspace(), nodeId);
            return node != null ? node.description : string.Empty;
        }
    }
}
