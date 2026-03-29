using System;
using System.Collections.Generic;

namespace GamifyHumanAI.Data
{
    /// <summary>
    /// Journey 的最小写服务（静态）。
    /// 目标：给 Map/Walking/Journal 场景提供明确、可直接调用的修改入口。
    /// </summary>
    public static class JourneyMutationService
    {
        public sealed class ChildDraft
        {
            public string title;
            public string description;
        }

        public static RoadmapNode AddChildNode(
            JourneyState state,
            string parentNodeId,
            string childTitle,
            string childDescription,
            long nowUnixSeconds)
        {
            var parent = JourneyQueryService.GetNodeById(state, parentNodeId);
            if (state == null || parent == null) return null;

            // 业务特判：
            // - 非 root 节点：仅叶子节点允许扩展
            // - root 节点：允许连续添加多个直接子节点（用于初始化阶段批量构树）
            bool isRoot = string.Equals(parent.nodeId, state.rootNodeId, StringComparison.Ordinal);
            if (!isRoot && !parent.isLeaf) return null;

            if (parent.childrenIds == null) parent.childrenIds = new List<string>();

            var child = new RoadmapNode
            {
                nodeId       = Guid.NewGuid().ToString(),
                title        = childTitle,
                description  = childDescription,
                order        = parent.childrenIds.Count,
                status       = NodeStatus.unlocked,

                parentId      = parent.nodeId,
                childrenIds   = new List<string>(),
                depth         = parent.depth + 1,
                isLeaf        = true,
                assignedRoleId = null,
                leafCount     = 1,
                isEditable    = true,
                isDeletable   = true,
                isExpandable  = true,
                terrainType   = parent.terrainType,
            };

            state.roadmap.Add(child);
            parent.childrenIds.Add(child.nodeId);

            RebuildNodeDerivedFields(state);
            state.updatedAt = nowUnixSeconds;

            AddEvent(
                state,
                EventType.map_update_applied,
                $"Child node added under [{parent.title}]: {child.title}",
                nowUnixSeconds,
                relatedNodeId: child.nodeId);

            return child;
        }

        public static List<RoadmapNode> ExpandLeafNodeToChildren(
            JourneyState state,
            string parentNodeId,
            IList<ChildDraft> children,
            long nowUnixSeconds)
        {
            var addedChildren = new List<RoadmapNode>();
            if (state == null || children == null || children.Count == 0)
                return addedChildren;

            var parent = JourneyQueryService.GetNodeById(state, parentNodeId);
            if (parent == null || !parent.isLeaf)
                return addedChildren;

            if (parent.childrenIds == null) parent.childrenIds = new List<string>();

            for (int i = 0; i < children.Count; i++)
            {
                var childDraft = children[i];
                if (childDraft == null) continue;

                var child = new RoadmapNode
                {
                    nodeId = Guid.NewGuid().ToString(),
                    title = childDraft.title,
                    description = childDraft.description,
                    order = parent.childrenIds.Count,
                    status = NodeStatus.unlocked,

                    parentId = parent.nodeId,
                    childrenIds = new List<string>(),
                    depth = parent.depth + 1,
                    isLeaf = true,
                    assignedRoleId = null,
                    leafCount = 1,
                    isEditable = true,
                    isDeletable = true,
                    isExpandable = true,
                    terrainType = parent.terrainType,
                };

                state.roadmap.Add(child);
                parent.childrenIds.Add(child.nodeId);
                addedChildren.Add(child);
            }

            if (addedChildren.Count == 0)
                return addedChildren;

            RebuildNodeDerivedFields(state);
            state.updatedAt = nowUnixSeconds;

            for (int i = 0; i < addedChildren.Count; i++)
            {
                var child = addedChildren[i];
                AddEvent(
                    state,
                    EventType.map_update_applied,
                    $"Child node added under [{parent.title}]: {child.title}",
                    nowUnixSeconds,
                    relatedNodeId: child.nodeId);
            }

            return addedChildren;
        }

        public static bool EditLeafNode(
            JourneyState state,
            string nodeId,
            string newTitle,
            string newDescription,
            long nowUnixSeconds)
        {
            var node = JourneyQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null || !node.isLeaf) return false;

            node.title = newTitle;
            node.description = newDescription;
            state.updatedAt = nowUnixSeconds;

            AddEvent(
                state,
                EventType.map_update_applied,
                $"Leaf node edited: {node.title}",
                nowUnixSeconds,
                relatedNodeId: node.nodeId);

            return true;
        }

        public static bool DeleteLeafNode(JourneyState state, string nodeId, long nowUnixSeconds)
        {
            var node = JourneyQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null || !node.isLeaf) return false;
            if (node.nodeId == state.rootNodeId) return false; // 根节点不能删

            var parent = JourneyQueryService.GetNodeById(state, node.parentId);
            if (parent == null || parent.childrenIds == null) return false;

            // 若节点绑定角色，先解除绑定
            if (!string.IsNullOrWhiteSpace(node.assignedRoleId))
            {
                var role = JourneyQueryService.GetRoleById(state, node.assignedRoleId);
                if (role != null && role.currentNodeId == node.nodeId)
                {
                    role.currentNodeId = null;
                    role.roleState = RoleState.Idle;
                    role.lastUpdateAt = nowUnixSeconds;
                }
                node.assignedRoleId = null;
            }

            parent.childrenIds.Remove(node.nodeId);
            state.roadmap.Remove(node);

            RebuildNodeDerivedFields(state);
            state.updatedAt = nowUnixSeconds;

            AddEvent(
                state,
                EventType.map_update_applied,
                $"Leaf node deleted: {node.title}",
                nowUnixSeconds,
                relatedNodeId: node.nodeId);

            return true;
        }

        public static bool AssignRoleToLeafNode(JourneyState state, string roleId, string nodeId, long nowUnixSeconds)
        {
            var role = JourneyQueryService.GetRoleById(state, roleId);
            var node = JourneyQueryService.GetNodeById(state, nodeId);
            if (state == null || role == null || node == null || !node.isLeaf) return false;

            // 一个角色只能绑定一个节点
            if (!string.IsNullOrWhiteSpace(role.currentNodeId) && role.currentNodeId != node.nodeId)
                return false;

            // 一个节点只能绑定一个角色
            if (!string.IsNullOrWhiteSpace(node.assignedRoleId) && node.assignedRoleId != role.roleId)
                return false;

            // 防止该角色已被其他叶子节点占用
            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var n = state.roadmap[i];
                if (n == null || !n.isLeaf || string.IsNullOrWhiteSpace(n.assignedRoleId)) continue;
                if (n.nodeId != node.nodeId && n.assignedRoleId == role.roleId) return false;
            }

            node.assignedRoleId = role.roleId;
            if (node.status == NodeStatus.unlocked || node.status == NodeStatus.locked)
                node.status = NodeStatus.in_progress;
            role.currentNodeId = node.nodeId;
            role.roleState = RoleState.Working;
            role.lastUpdateAt = nowUnixSeconds;
            state.updatedAt = nowUnixSeconds;

            AddEvent(
                state,
                EventType.role_state_changed,
                $"Role [{role.name}] assigned to leaf [{node.title}]",
                nowUnixSeconds,
                relatedNodeId: node.nodeId,
                sourceRoleId: role.roleId);

            return true;
        }

        public static bool UpdateRoleState(JourneyState state, string roleId, RoleState newState, long nowUnixSeconds)
        {
            var role = JourneyQueryService.GetRoleById(state, roleId);
            if (state == null || role == null) return false;

            var prev = role.roleState;
            role.roleState = newState;
            role.lastUpdateAt = nowUnixSeconds;
            state.updatedAt = nowUnixSeconds;

            AddEvent(
                state,
                EventType.role_state_changed,
                $"Role [{role.name}] state: {prev} -> {newState}",
                nowUnixSeconds,
                sourceRoleId: role.roleId);

            return true;
        }

        public static bool MarkLeafNodeCompleted(
            JourneyState state,
            string nodeId,
            Evidence evidence,
            long nowUnixSeconds)
        {
            var node = JourneyQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null || !node.isLeaf) return false;

            node.status = NodeStatus.completed;
            node.evidence = evidence;

            if (!string.IsNullOrWhiteSpace(node.assignedRoleId))
            {
                var role = JourneyQueryService.GetRoleById(state, node.assignedRoleId);
                if (role != null)
                {
                    role.roleState = RoleState.FinishedWaitingClaim;
                    role.lastUpdateAt = nowUnixSeconds;
                }
            }

            state.updatedAt = nowUnixSeconds;
            AddEvent(
                state,
                EventType.map_update_applied,
                $"Leaf node completed: {node.title}",
                nowUnixSeconds,
                relatedNodeId: node.nodeId,
                sourceRoleId: node.assignedRoleId);

            return true;
        }

        public static bool ClaimCompletedRoleReward(JourneyState state, string roleId, long nowUnixSeconds)
        {
            var role = JourneyQueryService.GetRoleById(state, roleId);
            if (state == null || role == null) return false;
            if (role.roleState != RoleState.FinishedWaitingClaim) return false;

            var node = JourneyQueryService.GetNodeById(state, role.currentNodeId);
            if (node != null && node.assignedRoleId == role.roleId)
                node.assignedRoleId = null;

            // 记录成就（Journal Scene 可直接读取）
            if (node != null && node.status == NodeStatus.completed)
            {
                if (state.achievements == null) state.achievements = new List<AchievementRecord>();
                state.achievements.Add(new AchievementRecord
                {
                    achievementId = Guid.NewGuid().ToString(),
                    title         = $"完成叶子任务：{node.title}",
                    description   = $"角色 {role.name} 已领取任务奖励",
                    unlockedAt    = nowUnixSeconds,
                    relatedNodeId = node.nodeId,
                });
            }

            role.currentNodeId = null;
            role.roleState = RoleState.Idle;
            role.spawnedInWalkingScene = false;
            role.lastUpdateAt = nowUnixSeconds;
            state.updatedAt = nowUnixSeconds;

            AddEvent(
                state,
                EventType.user_action,
                $"Role [{role.name}] claimed reward",
                nowUnixSeconds,
                relatedNodeId: node != null ? node.nodeId : null,
                sourceRoleId: role.roleId);

            return true;
        }

        // ── 私有辅助方法 ──────────────────────────────────────

        /// <summary>
        /// 重建节点派生字段（depth / isLeaf / isEditable / isDeletable / isExpandable / leafCount）。
        /// </summary>
        private static void RebuildNodeDerivedFields(JourneyState state)
        {
            if (state == null || state.roadmap == null) return;

            var nodeById = new Dictionary<string, RoadmapNode>(StringComparer.Ordinal);
            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var node = state.roadmap[i];
                if (node == null || string.IsNullOrWhiteSpace(node.nodeId)) continue;

                if (node.childrenIds == null) node.childrenIds = new List<string>();
                if (!nodeById.ContainsKey(node.nodeId))
                    nodeById.Add(node.nodeId, node);
            }

            var root = JourneyQueryService.GetRootNode(state);
            if (root != null)
            {
                // 使用 BFS 计算 depth
                root.depth = 0;
                var queue = new Queue<RoadmapNode>();
                queue.Enqueue(root);
                while (queue.Count > 0)
                {
                    var parent = queue.Dequeue();
                    if (parent.childrenIds == null) parent.childrenIds = new List<string>();
                    for (int i = 0; i < parent.childrenIds.Count; i++)
                    {
                        var childId = parent.childrenIds[i];
                        if (!nodeById.TryGetValue(childId, out var child)) continue;

                        child.depth = parent.depth + 1;
                        queue.Enqueue(child);
                    }
                }
            }

            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var node = state.roadmap[i];
                if (node == null) continue;

                node.isLeaf = node.childrenIds == null || node.childrenIds.Count == 0;
                node.isEditable = node.isLeaf;
                node.isExpandable = node.isLeaf;
                node.isDeletable = node.isLeaf && node.nodeId != state.rootNodeId;

                if (!node.isLeaf)
                    node.assignedRoleId = null;
            }

            RecalculateLeafCounts(state);
        }

        /// <summary>
        /// 自底向上重算 leafCount。若结构异常，则降级为按 isLeaf 计数。
        /// </summary>
        private static void RecalculateLeafCounts(JourneyState state)
        {
            if (state == null || state.roadmap == null) return;

            var nodeById = new Dictionary<string, RoadmapNode>(StringComparer.Ordinal);
            for (int i = 0; i < state.roadmap.Count; i++)
            {
                var n = state.roadmap[i];
                if (n != null && !string.IsNullOrWhiteSpace(n.nodeId) && !nodeById.ContainsKey(n.nodeId))
                    nodeById.Add(n.nodeId, n);
            }

            int CountLeafInSubtree(RoadmapNode node)
            {
                if (node == null) return 0;
                if (node.childrenIds == null || node.childrenIds.Count == 0)
                {
                    node.leafCount = 1;
                    return 1;
                }

                int sum = 0;
                for (int i = 0; i < node.childrenIds.Count; i++)
                {
                    var childId = node.childrenIds[i];
                    if (nodeById.TryGetValue(childId, out var child))
                        sum += CountLeafInSubtree(child);
                }

                if (sum <= 0) sum = node.isLeaf ? 1 : 0;
                node.leafCount = sum;
                return sum;
            }

            var root = JourneyQueryService.GetRootNode(state);
            if (root != null)
            {
                CountLeafInSubtree(root);
            }
            else
            {
                // 无根时降级：每个节点独立计算
                for (int i = 0; i < state.roadmap.Count; i++)
                {
                    var n = state.roadmap[i];
                    if (n == null) continue;
                    n.leafCount = n.isLeaf ? 1 : 0;
                }
            }
        }

        /// <summary>追加一条事件日志，state.eventLog 为空时自动初始化。</summary>
        private static void AddEvent(
            JourneyState state,
            EventType eventType,
            string summary,
            long nowUnixSeconds,
            string relatedNodeId = null,
            string sourceRoleId = null)
        {
            if (state == null) return;
            if (state.eventLog == null) state.eventLog = new List<EventRecord>();

            state.eventLog.Add(new EventRecord
            {
                eventId = Guid.NewGuid().ToString(),
                eventType = eventType,
                timestamp = nowUnixSeconds,
                summary = summary,
                relatedNodeId = relatedNodeId,
                sourceRoleId = sourceRoleId
            });
        }
    }
}
