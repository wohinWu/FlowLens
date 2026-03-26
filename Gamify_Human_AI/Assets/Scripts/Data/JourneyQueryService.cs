using System.Collections.Generic;

namespace GamifyHumanAI.Data
{
    /// <summary>
    /// Journey 的只读查询服务（静态）。
    /// 查找失败时返回 null 或空列表，不抛异常。
    /// </summary>
    public static class JourneyQueryService
    {
        public static RoadmapNode GetRootNode(JourneyState state)
        {
            if (state == null || state.roadmap == null) return null;
            if (!string.IsNullOrWhiteSpace(state.rootNodeId))
                return GetNodeById(state, state.rootNodeId);

            // 兼容旧数据：rootNodeId 为空时按 parentId 为空查找
            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var node = state.roadmap[i];
                if (node != null && string.IsNullOrWhiteSpace(node.parentId))
                    return node;
            }
            return null;
        }

        public static RoadmapNode GetNodeById(JourneyState state, string nodeId)
        {
            if (state == null || state.roadmap == null || string.IsNullOrWhiteSpace(nodeId)) return null;
            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var node = state.roadmap[i];
                if (node != null && node.nodeId == nodeId) return node;
            }
            return null;
        }

        public static Role GetRoleById(JourneyState state, string roleId)
        {
            if (state == null || state.roles == null || string.IsNullOrWhiteSpace(roleId)) return null;
            for (int i = 0; i < state.roles.Count; i++)
            {
                var role = state.roles[i];
                if (role != null && role.roleId == roleId) return role;
            }
            return null;
        }

        public static List<RoadmapNode> GetChildren(JourneyState state, string parentNodeId)
        {
            var children = new List<RoadmapNode>();
            var parent = GetNodeById(state, parentNodeId);
            if (parent == null || parent.childrenIds == null) return children;

            for (int i = 0; i < parent.childrenIds.Count; i++)
            {
                var child = GetNodeById(state, parent.childrenIds[i]);
                if (child != null) children.Add(child);
            }
            return children;
        }

        public static List<RoadmapNode> GetLeafNodes(JourneyState state)
        {
            var leaves = new List<RoadmapNode>();
            if (state == null || state.roadmap == null) return leaves;

            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var node = state.roadmap[i];
                if (node != null && node.isLeaf) leaves.Add(node);
            }
            return leaves;
        }

        public static List<RoadmapNode> GetAssignedLeafNodes(JourneyState state)
        {
            var nodes = new List<RoadmapNode>();
            if (state == null || state.roadmap == null) return nodes;

            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var node = state.roadmap[i];
                if (node != null && node.isLeaf && !string.IsNullOrWhiteSpace(node.assignedRoleId))
                    nodes.Add(node);
            }
            return nodes;
        }

        public static List<Role> GetWorkingRoles(JourneyState state)
        {
            var roles = new List<Role>();
            if (state == null || state.roles == null) return roles;

            for (int i = 0; i < state.roles.Count; i++)
            {
                var role = state.roles[i];
                if (role != null && role.roleState == RoleState.Working)
                    roles.Add(role);
            }
            return roles;
        }

        public static int GetLeafCount(JourneyState state)
        {
            var root = GetRootNode(state);
            if (root != null && root.leafCount > 0)
                return root.leafCount;

            int count = 0;
            var leaves = GetLeafNodes(state);
            for (int i = 0; i < leaves.Count; i++) count++;
            return count;
        }
    }
}
