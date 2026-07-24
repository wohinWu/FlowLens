// ============================================================
// WorkspaceManager.cs
// 数据层统一服务入口（纯 C# 单例）。
// 持有当前 active WorkspaceState，封装写操作并通过事件通知 UI。
// ============================================================

using System;
using System.Collections.Generic;

namespace FlowLens.Data
{
    public class WorkspaceManager
    {
        private static WorkspaceManager _instance;
        public static WorkspaceManager Instance => _instance ??= new WorkspaceManager();

        public static void Initialize(string saveDir = null)
        {
            if (_instance != null) return;
            _instance = new WorkspaceManager(new WorkspaceRepository(saveDir));
        }

        public static void Reset() => _instance = null;

        private WorkspaceState _active;
        private readonly WorkspaceRepository _repo;

        /// <summary>active 工作区结构/内容变化时触发（UI 刷新地图/详情）。</summary>
        public event Action<WorkspaceState> OnWorkspaceChanged;

        /// <summary>报告集合变化时触发（望远镜/报告页气泡刷新）。</summary>
        public event Action<WorkspaceState> OnReportsChanged;

        private WorkspaceManager() : this(new WorkspaceRepository()) { }
        private WorkspaceManager(WorkspaceRepository repo)
        {
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        }

        public WorkspaceRepository Repository => _repo;

        private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        // ── 生命周期 ─────────────────────────────────────────

        public WorkspaceState CreateNewWorkspace(string title, string goal)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("title cannot be empty");
            if (string.IsNullOrWhiteSpace(goal)) throw new ArgumentException("goal cannot be empty");

            _active = WorkspaceFactory.CreateNewWorkspace(title.Trim(), goal.Trim(), Now());
            WorkspaceMutationService.AddEvent(_active, WorkspaceEventType.user_action, $"Workspace created: {title}", Now());
            NotifyChanged();
            return _active;
        }

        public void SetActiveWorkspace(WorkspaceState state)
        {
            _active = state ?? throw new ArgumentNullException(nameof(state));
            NotifyChanged();
            NotifyReportsChanged();
        }

        public WorkspaceState GetActiveWorkspace() => _active;
        public bool HasActiveWorkspace => _active != null;

        public void Save()
        {
            if (_active == null) return;
            _repo.Save(_active);
        }

        public void Load(string workspaceId)
        {
            _active = _repo.Load(workspaceId);
            NotifyChanged();
            NotifyReportsChanged();
        }

        public WorkspaceIndex ListWorkspaces() => _repo.LoadIndex();

        // ── 写操作包装（自动落盘 + 通知）────────────────────

        public List<ObservationPoint> ExpandLeaf(string parentId, IList<WorkspaceMutationService.ChildDraft> drafts)
        {
            AssertActive();
            var added = WorkspaceMutationService.ExpandLeafNodeToChildren(_active, parentId, drafts, Now());
            SaveAndNotify();
            return added;
        }

        public bool EditLeaf(string nodeId, string title, string description)
        {
            AssertActive();
            bool ok = WorkspaceMutationService.EditLeafNode(_active, nodeId, title, description, Now());
            if (ok) SaveAndNotify();
            return ok;
        }

        public bool DeleteLeaf(string nodeId)
        {
            AssertActive();
            bool ok = WorkspaceMutationService.DeleteLeafNode(_active, nodeId, Now());
            if (ok) SaveAndNotify();
            return ok;
        }

        public bool SetAssignee(string nodeId, AssigneeType type, string toolName, string toolLink, string projectFolderPath, AiRole aiRole)
        {
            AssertActive();
            bool ok = WorkspaceMutationService.SetAssignee(_active, nodeId, type, toolName, toolLink, projectFolderPath, aiRole, Now());
            if (ok) SaveAndNotify();
            return ok;
        }

        public bool ClearAssignee(string nodeId)
        {
            AssertActive();
            bool ok = WorkspaceMutationService.ClearAssignee(_active, nodeId, Now());
            if (ok) SaveAndNotify();
            return ok;
        }

        public bool SetNodeStatus(string nodeId, PointStatus status, Evidence evidence = null)
        {
            AssertActive();
            bool ok = WorkspaceMutationService.SetNodeStatus(_active, nodeId, status, evidence, Now());
            if (ok) SaveAndNotify();
            return ok;
        }

        public ObservationReport ApplyIncomingReport(ObservationReport report)
        {
            AssertActive();
            var added = WorkspaceMutationService.AddOrSupersedeReport(_active, report, Now());
            Save();
            NotifyChanged();
            NotifyReportsChanged();
            return added;
        }

        public bool ResolveReport(string reportId, UserDecision decision)
        {
            AssertActive();
            bool ok = WorkspaceMutationService.ResolveReport(_active, reportId, decision, Now());
            if (ok)
            {
                Save();
                NotifyChanged();
                NotifyReportsChanged();
            }
            return ok;
        }

        public void AgeReports()
        {
            if (_active == null) return;
            WorkspaceMutationService.AgeReports(_active, Now());
            NotifyReportsChanged();
        }

        // ── 内部 ─────────────────────────────────────────────

        private void SaveAndNotify()
        {
            Save();
            NotifyChanged();
        }

        private void NotifyChanged() => OnWorkspaceChanged?.Invoke(_active);
        private void NotifyReportsChanged() => OnReportsChanged?.Invoke(_active);

        private void AssertActive()
        {
            if (_active == null)
                throw new InvalidOperationException("No active workspace. Call CreateNewWorkspace or Load first.");
        }
    }
}
