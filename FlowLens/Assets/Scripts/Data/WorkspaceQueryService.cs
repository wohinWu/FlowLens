using System.Collections.Generic;

namespace FlowLens.Data
{
    /// <summary>
    /// Workspace 只读查询服务（静态）。查找失败返回 null / 空列表，不抛异常。
    /// </summary>
    public static class WorkspaceQueryService
    {
        public static ObservationPoint GetRootNode(WorkspaceState state)
        {
            if (state == null || state.nodes == null) return null;
            if (!string.IsNullOrWhiteSpace(state.rootNodeId))
            {
                var root = GetNodeById(state, state.rootNodeId);
                if (root != null) return root;
            }

            for (int i = 0; i < state.nodes.Count; i++)
            {
                var n = state.nodes[i];
                if (n != null && string.IsNullOrWhiteSpace(n.parentId))
                    return n;
            }
            return null;
        }

        public static ObservationPoint GetNodeById(WorkspaceState state, string nodeId)
        {
            if (state == null || state.nodes == null || string.IsNullOrWhiteSpace(nodeId)) return null;
            for (int i = 0; i < state.nodes.Count; i++)
            {
                var n = state.nodes[i];
                if (n != null && n.nodeId == nodeId) return n;
            }
            return null;
        }

        public static List<ObservationPoint> GetChildren(WorkspaceState state, string parentNodeId)
        {
            var children = new List<ObservationPoint>();
            var parent = GetNodeById(state, parentNodeId);
            if (parent == null || parent.childrenIds == null) return children;

            for (int i = 0; i < parent.childrenIds.Count; i++)
            {
                var child = GetNodeById(state, parent.childrenIds[i]);
                if (child != null) children.Add(child);
            }
            return children;
        }

        public static List<ObservationPoint> GetLeafNodes(WorkspaceState state)
        {
            var leaves = new List<ObservationPoint>();
            if (state == null || state.nodes == null) return leaves;
            for (int i = 0; i < state.nodes.Count; i++)
            {
                var n = state.nodes[i];
                if (n != null && n.isLeaf) leaves.Add(n);
            }
            return leaves;
        }

        /// <summary>可被望远镜观察的叶子节点（已绑定执行者）。</summary>
        public static List<ObservationPoint> GetObservableLeafNodes(WorkspaceState state)
        {
            var nodes = new List<ObservationPoint>();
            if (state == null || state.nodes == null) return nodes;
            for (int i = 0; i < state.nodes.Count; i++)
            {
                var n = state.nodes[i];
                if (n != null && n.isLeaf && n.HasAssignee) nodes.Add(n);
            }
            return nodes;
        }

        public static int GetLeafCount(WorkspaceState state)
        {
            var root = GetRootNode(state);
            if (root != null && root.leafCount > 0) return root.leafCount;
            return GetLeafNodes(state).Count;
        }

        public static int GetVerifiedCount(WorkspaceState state)
        {
            if (state == null || state.nodes == null) return 0;
            int count = 0;
            for (int i = 0; i < state.nodes.Count; i++)
            {
                var n = state.nodes[i];
                if (n != null && n.isLeaf && n.status == PointStatus.verified_complete) count++;
            }
            return count;
        }

        public static ObservationReport GetReportById(WorkspaceState state, string reportId)
        {
            if (state == null || state.reports == null || string.IsNullOrWhiteSpace(reportId)) return null;
            for (int i = 0; i < state.reports.Count; i++)
            {
                var r = state.reports[i];
                if (r != null && r.reportId == reportId) return r;
            }
            return null;
        }

        public static List<ObservationReport> GetPendingReports(WorkspaceState state)
        {
            var list = new List<ObservationReport>();
            if (state == null || state.reports == null) return list;
            for (int i = 0; i < state.reports.Count; i++)
            {
                var r = state.reports[i];
                if (r != null && r.reportStatus == ReportStatus.pending) list.Add(r);
            }
            return list;
        }

        public static List<ObservationReport> GetReportsForNode(WorkspaceState state, string nodeId)
        {
            var list = new List<ObservationReport>();
            if (state == null || state.reports == null || string.IsNullOrWhiteSpace(nodeId)) return list;
            for (int i = 0; i < state.reports.Count; i++)
            {
                var r = state.reports[i];
                if (r != null && r.nodeId == nodeId) list.Add(r);
            }
            return list;
        }
    }
}
