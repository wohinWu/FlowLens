using System;
using System.Collections.Generic;

namespace GamifyHumanAI.Data
{
    /// <summary>
    /// JourneyState 最小创建工厂。
    /// 目标：一次性构建可运行的初始 Journey（含根节点）。
    /// </summary>
    public static class JourneyFactory
    {
        /// <summary>
        /// 创建新的 JourneyState：
        /// - 自动生成 journeyId
        /// - 自动创建根节点并设置 rootNodeId
        /// - 初始化 createdAt / updatedAt / eventLog / achievements
        /// - status 默认 Draft
        /// </summary>
        public static JourneyState CreateNewJourney(
            string journeyName,
            string goal,
            List<Role> initialRoles,
            long nowUnixSeconds)
        {
            string rootNodeId = Guid.NewGuid().ToString();
            var rootNode = new RoadmapNode
            {
                nodeId      = rootNodeId,
                title       = string.IsNullOrWhiteSpace(goal) ? "Root Goal" : goal,
                description = goal,
                order       = 0,
                status      = NodeStatus.unlocked,

                // 树相关字段
                parentId     = null,
                childrenIds  = new List<string>(),
                depth        = 0,
                isLeaf       = true,
                assignedRoleId = null,
                leafCount    = 1,
                isEditable   = true,
                isDeletable  = false, // 根节点不可删
                isExpandable = true,
                terrainType  = null,
            };

            var state = new JourneyState
            {
                journeyId   = Guid.NewGuid().ToString(),
                name        = journeyName,
                goal        = goal,
                status      = JourneyStatus.Draft,
                rootNodeId  = rootNodeId,
                createdAt   = nowUnixSeconds,
                updatedAt   = nowUnixSeconds,
                roles       = initialRoles ?? new List<Role>(),
                roadmap     = new List<RoadmapNode> { rootNode },
                eventLog    = new List<EventRecord>(),
                achievements = new List<AchievementRecord>(),
            };

            return state;
        }
    }
}
