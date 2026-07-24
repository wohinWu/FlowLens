using System;
using System.Collections.Generic;

namespace FlowLens.Data
{
    /// <summary>
    /// WorkspaceState 创建工厂。一次性构建含根观察点的初始工作区。
    /// </summary>
    public static class WorkspaceFactory
    {
        public static WorkspaceState CreateNewWorkspace(string title, string goal, long nowUnixSeconds)
        {
            string workspaceId = Guid.NewGuid().ToString();
            string rootNodeId = Guid.NewGuid().ToString();

            // 根节点标题采用用户输入的“名字”（而非目标描述）；描述保留完整目标文本。
            // 节点在地图上的展示会由 TitleUtils 进一步压缩，这里保存完整名字供详情页显示。
            string rootTitle = !string.IsNullOrWhiteSpace(title) ? title.Trim() : (goal ?? "Observation Goal");

            var rootNode = new ObservationPoint
            {
                nodeId = rootNodeId,
                workspaceId = workspaceId,
                title = rootTitle,
                description = goal,
                order = 0,
                status = PointStatus.in_progress,

                parentId = null,
                childrenIds = new List<string>(),
                depth = 0,
                isLeaf = true,
                leafCount = 1,
                isEditable = true,
                isDeletable = false,
                isExpandable = true,

                assigneeType = AssigneeType.unassigned,
                aiRole = AiRole.none,

                createdAt = nowUnixSeconds,
                updatedAt = nowUnixSeconds,
                reportIds = new List<string>(),
            };

            var state = new WorkspaceState
            {
                schemaVersion = 1,
                workspaceId = workspaceId,
                title = title,
                goal = goal,
                status = WorkspaceStatus.active,
                rootNodeId = rootNodeId,
                createdAt = nowUnixSeconds,
                updatedAt = nowUnixSeconds,
                nodes = new List<ObservationPoint> { rootNode },
                reports = new List<ObservationReport>(),
                journal = new JournalEntry
                {
                    journalId = Guid.NewGuid().ToString(),
                    workspaceId = workspaceId,
                    summary = string.Empty,
                    createdAt = nowUnixSeconds,
                    updatedAt = nowUnixSeconds,
                },
                eventLog = new List<EventRecord>(),
                achievements = new List<AchievementRecord>(),
            };

            return state;
        }
    }
}
