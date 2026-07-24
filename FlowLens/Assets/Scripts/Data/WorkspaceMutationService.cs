using System;
using System.Collections.Generic;

namespace FlowLens.Data
{
    /// <summary>
    /// Workspace 写服务（静态）。所有结构性修改都经由此类，
    /// 保证派生字段（depth/isLeaf/leafCount/可操作位）与 updatedAt、eventLog 一致。
    /// </summary>
    public static class WorkspaceMutationService
    {
        public sealed class ChildDraft
        {
            public string title;
            public string description;
        }

        // ── 节点拆分 / 新增 ──────────────────────────────────

        public static List<ObservationPoint> ExpandLeafNodeToChildren(
            WorkspaceState state, string parentNodeId, IList<ChildDraft> children, long now, bool childrenSuggested = true)
        {
            var added = new List<ObservationPoint>();
            if (state == null || children == null || children.Count == 0) return added;

            var parent = WorkspaceQueryService.GetNodeById(state, parentNodeId);
            if (parent == null) return added;

            bool isRoot = string.Equals(parent.nodeId, state.rootNodeId, StringComparison.Ordinal);
            if (!isRoot && !parent.isLeaf) return added;

            if (parent.childrenIds == null) parent.childrenIds = new List<string>();

            // 父节点变为非叶子后清除其执行者绑定；用户拆分即视为已确认该父节点
            parent.assigneeType = AssigneeType.unassigned;
            parent.toolName = null;
            parent.toolLink = null;
            parent.projectFolderPath = null;
            parent.isSuggested = false;

            for (int i = 0; i < children.Count; i++)
            {
                var draft = children[i];
                if (draft == null) continue;

                var child = new ObservationPoint
                {
                    nodeId = Guid.NewGuid().ToString(),
                    workspaceId = state.workspaceId,
                    title = draft.title,
                    description = draft.description,
                    order = parent.childrenIds.Count,
                    status = PointStatus.not_started,

                    parentId = parent.nodeId,
                    childrenIds = new List<string>(),
                    depth = parent.depth + 1,
                    isLeaf = true,
                    leafCount = 1,
                    isEditable = true,
                    isDeletable = true,
                    isExpandable = true,
                    isSuggested = childrenSuggested,

                    assigneeType = AssigneeType.unassigned,
                    aiRole = AiRole.none,
                    createdAt = now,
                    updatedAt = now,
                    reportIds = new List<string>(),
                };

                state.nodes.Add(child);
                parent.childrenIds.Add(child.nodeId);
                added.Add(child);
            }

            if (added.Count == 0) return added;

            RebuildDerivedFields(state);
            state.updatedAt = now;

            for (int i = 0; i < added.Count; i++)
            {
                AddEvent(state, WorkspaceEventType.user_action,
                    $"Observation point added under [{parent.title}]: {added[i].title}", now, added[i].nodeId);
            }
            return added;
        }

        // ── 编辑 / 重命名 / 删除 ─────────────────────────────

        public static bool EditLeafNode(WorkspaceState state, string nodeId, string newTitle, string newDescription, long now)
        {
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null || !node.isLeaf) return false;
            if (string.IsNullOrWhiteSpace(newTitle)) return false;

            node.title = newTitle;
            node.description = newDescription;
            node.isSuggested = false;
            node.updatedAt = now;
            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.user_action, $"Observation point edited: {node.title}", now, node.nodeId);
            return true;
        }

        public static bool RenameNode(WorkspaceState state, string nodeId, string newTitle, long now)
        {
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null || string.IsNullOrWhiteSpace(newTitle)) return false;
            node.title = newTitle;
            node.isSuggested = false;
            node.updatedAt = now;
            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.user_action, $"Observation point renamed: {node.title}", now, node.nodeId);
            return true;
        }

        public static bool DeleteLeafNode(WorkspaceState state, string nodeId, long now)
        {
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null || !node.isLeaf) return false;
            if (node.nodeId == state.rootNodeId) return false;

            var parent = WorkspaceQueryService.GetNodeById(state, node.parentId);
            if (parent == null || parent.childrenIds == null) return false;

            parent.childrenIds.Remove(node.nodeId);
            state.nodes.Remove(node);

            // 移除该节点关联的报告
            if (state.reports != null)
                state.reports.RemoveAll(r => r != null && r.nodeId == node.nodeId);

            RebuildDerivedFields(state);
            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.user_action, $"Observation point deleted: {node.title}", now, node.nodeId);
            return true;
        }

        // ── 执行者绑定 ───────────────────────────────────────

        public static bool SetAssignee(
            WorkspaceState state, string nodeId, AssigneeType type,
            string toolName, string toolLink, string projectFolderPath, AiRole aiRole, long now)
        {
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null || !node.isLeaf) return false;

            node.assigneeType = type;
            node.toolName = string.IsNullOrWhiteSpace(toolName) ? null : toolName.Trim();
            node.toolLink = string.IsNullOrWhiteSpace(toolLink) ? null : toolLink.Trim();
            node.projectFolderPath = string.IsNullOrWhiteSpace(projectFolderPath) ? null : projectFolderPath.Trim();
            node.aiRole = aiRole;
            if (type != AssigneeType.unassigned) node.isSuggested = false;

            if (type != AssigneeType.unassigned &&
                (node.status == PointStatus.not_started))
            {
                node.status = PointStatus.in_progress;
            }

            node.updatedAt = now;
            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.user_action,
                $"Work thread linked to [{node.title}] as {type}", now, node.nodeId);
            return true;
        }

        public static bool ClearAssignee(WorkspaceState state, string nodeId, long now)
        {
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null) return false;

            node.assigneeType = AssigneeType.unassigned;
            node.toolName = null;
            node.toolLink = null;
            node.projectFolderPath = null;
            node.aiRole = AiRole.none;
            node.updatedAt = now;
            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.user_action, $"Work thread unlinked from [{node.title}]", now, node.nodeId);
            return true;
        }

        // 停止观察：清空该节点执行者绑定（不产生额外事件，调用方已记 report_resolved）。
        // 后端 watcher 的注销由 UI 层通过 /agent/flowlens/unregister 完成。
        private static void StopObserving(ObservationPoint node)
        {
            if (node == null) return;
            node.assigneeType = AssigneeType.unassigned;
            node.toolName = null;
            node.toolLink = null;
            node.projectFolderPath = null;
            node.aiRole = AiRole.none;
        }

        // ── 状态变更 ─────────────────────────────────────────

        public static bool SetNodeStatus(WorkspaceState state, string nodeId, PointStatus status, Evidence evidence, long now)
        {
            var node = WorkspaceQueryService.GetNodeById(state, nodeId);
            if (state == null || node == null) return false;

            var prev = node.status;
            node.status = status;
            if (evidence != null) node.evidence = evidence;
            node.isSuggested = false;
            node.updatedAt = now;
            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.point_status_changed,
                $"[{node.title}] status: {prev} -> {status}", now, node.nodeId);

            if (status == PointStatus.verified_complete)
                AddAchievement(state, $"点亮观察点：{node.title}", "用户确认了该观察点的完成进展", now, node.nodeId);

            RebuildJournal(state, now);
            return true;
        }

        // ── 报告 ─────────────────────────────────────────────

        /// <summary>
        /// 应用一条新报告（来自后端 WS 或手动）。
        /// 同节点的旧 pending 报告会被标记 superseded（情况 B）。
        /// </summary>
        public static ObservationReport AddOrSupersedeReport(WorkspaceState state, ObservationReport incoming, long now)
        {
            if (state == null || incoming == null) return null;
            if (state.reports == null) state.reports = new List<ObservationReport>();

            if (string.IsNullOrWhiteSpace(incoming.reportId))
                incoming.reportId = Guid.NewGuid().ToString();

            // 去重：同一 reportId 已存在则直接返回旧报告（HTTP 返回 + WS 推送可能重复）。
            var existing = WorkspaceQueryService.GetReportById(state, incoming.reportId);
            if (existing != null) return existing;

            incoming.workspaceId = state.workspaceId;
            if (incoming.createdAt <= 0) incoming.createdAt = now;
            incoming.reportStatus = ReportStatus.pending;

            // 旧 pending 报告被新报告替代
            for (int i = 0; i < state.reports.Count; i++)
            {
                var r = state.reports[i];
                if (r != null && r.nodeId == incoming.nodeId && r.reportStatus == ReportStatus.pending)
                    r.reportStatus = ReportStatus.superseded;
            }

            state.reports.Add(incoming);
            var node = WorkspaceQueryService.GetNodeById(state, incoming.nodeId);
            if (node != null)
            {
                if (node.reportIds == null) node.reportIds = new List<string>();
                node.reportIds.Add(incoming.reportId);

                // 候选状态映射到节点（仅候选，不直接 verified）
                if (incoming.reportType == ReportType.candidate_complete && node.status == PointStatus.in_progress)
                    node.status = PointStatus.candidate_complete;
                else if (incoming.reportType == ReportType.blocked)
                    node.status = PointStatus.blocked;
            }

            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.report_generated, $"Report generated: {incoming.title}", now, incoming.nodeId);
            return incoming;
        }

        /// <summary>
        /// 用户裁决报告（UI 收敛为 3 种：确认完成[两步:已验证/待验证] / 中止观察 / 忽略）。
        /// confirmed → 节点 verified_complete + 停止观察（清 assignee）；
        /// marked_pending → 节点 pending_verification（保持观察）；
        /// stopped_observing → 报告归档巢记 + 停止观察（清 assignee），候选回 in_progress；
        /// ignored → 报告 resolved，候选回 in_progress（保持观察）；
        /// continued/split_node/marked_blocked 保留于数据层，UI 不再直接触发。
        /// </summary>
        public static bool ResolveReport(WorkspaceState state, string reportId, UserDecision decision, long now)
        {
            var report = WorkspaceQueryService.GetReportById(state, reportId);
            if (state == null || report == null) return false;

            report.userDecision = decision;
            var node = WorkspaceQueryService.GetNodeById(state, report.nodeId);

            switch (decision)
            {
                case UserDecision.confirmed:
                    report.reportStatus = ReportStatus.resolved;
                    report.resolvedAt = now;
                    if (node != null)
                    {
                        var ev = report.evidence ?? new Evidence
                        {
                            sourceLabel = node.toolName ?? node.assigneeType.ToString(),
                            quote = report.summary,
                            rule = "user_confirmed",
                            confidence = 1f,
                        };
                        SetNodeStatus(state, node.nodeId, PointStatus.verified_complete, ev, now);
                        // 确认完成即停止观察：清除执行者（后端 watcher 由 UI 层注销）。
                        StopObserving(node);
                    }
                    AddJournalKeyReport(state, report.reportId);
                    break;

                case UserDecision.stopped_observing:
                    // 「删除报告并中止观察」：归档到巢记（保留痕迹，非物理删除）+ 停止观察。
                    report.reportStatus = ReportStatus.resolved;
                    report.resolvedAt = now;
                    if (node != null)
                    {
                        if (node.status == PointStatus.candidate_complete)
                            node.status = PointStatus.in_progress;
                        StopObserving(node);
                    }
                    AddJournalKeyReport(state, report.reportId);
                    break;

                case UserDecision.ignored:
                    report.reportStatus = ReportStatus.resolved;
                    report.resolvedAt = now;
                    if (node != null && node.status == PointStatus.candidate_complete)
                        node.status = PointStatus.in_progress;
                    break;

                case UserDecision.marked_blocked:
                    report.reportStatus = ReportStatus.resolved;
                    report.resolvedAt = now;
                    if (node != null) node.status = PointStatus.blocked;
                    break;

                case UserDecision.marked_pending:
                    report.reportStatus = ReportStatus.resolved;
                    report.resolvedAt = now;
                    if (node != null) node.status = PointStatus.pending_verification;
                    break;

                case UserDecision.continued:
                default:
                    // 保持 pending，仅记录用户选择继续观察
                    break;
            }

            state.updatedAt = now;
            AddEvent(state, WorkspaceEventType.report_resolved,
                $"Report [{report.title}] decision: {decision}", now, report.nodeId);
            RebuildJournal(state, now);
            return true;
        }

        /// <summary>对长期无处理的 pending 报告做 stale/expired 老化（情况 C）。</summary>
        public static void AgeReports(WorkspaceState state, long now, long staleAfterSec = 1800, long expireAfterSec = 86400)
        {
            if (state == null || state.reports == null) return;
            for (int i = 0; i < state.reports.Count; i++)
            {
                var r = state.reports[i];
                if (r == null || r.reportStatus != ReportStatus.pending) continue;
                long age = now - r.createdAt;
                if (age >= expireAfterSec) r.reportStatus = ReportStatus.expired;
                else if (age >= staleAfterSec) r.reportStatus = ReportStatus.stale;
            }
        }

        // ── 派生字段重建 ─────────────────────────────────────

        public static void RebuildDerivedFields(WorkspaceState state)
        {
            if (state == null || state.nodes == null) return;

            var byId = new Dictionary<string, ObservationPoint>(StringComparer.Ordinal);
            foreach (var n in state.nodes)
            {
                if (n == null || string.IsNullOrWhiteSpace(n.nodeId)) continue;
                if (n.childrenIds == null) n.childrenIds = new List<string>();
                if (!byId.ContainsKey(n.nodeId)) byId.Add(n.nodeId, n);
            }

            var root = WorkspaceQueryService.GetRootNode(state);
            if (root != null)
            {
                root.depth = 0;
                var queue = new Queue<ObservationPoint>();
                queue.Enqueue(root);
                while (queue.Count > 0)
                {
                    var p = queue.Dequeue();
                    foreach (var cid in p.childrenIds)
                    {
                        if (byId.TryGetValue(cid, out var c))
                        {
                            c.depth = p.depth + 1;
                            queue.Enqueue(c);
                        }
                    }
                }
            }

            foreach (var n in state.nodes)
            {
                if (n == null) continue;
                n.isLeaf = n.childrenIds == null || n.childrenIds.Count == 0;
                n.isEditable = n.isLeaf;
                n.isExpandable = n.isLeaf;
                n.isDeletable = n.isLeaf && n.nodeId != state.rootNodeId;
                if (!n.isLeaf) n.assigneeType = AssigneeType.unassigned;
            }

            RecalculateLeafCounts(state, byId, root);
        }

        private static void RecalculateLeafCounts(WorkspaceState state, Dictionary<string, ObservationPoint> byId, ObservationPoint root)
        {
            int CountLeaf(ObservationPoint node)
            {
                if (node == null) return 0;
                if (node.childrenIds == null || node.childrenIds.Count == 0)
                {
                    node.leafCount = 1;
                    return 1;
                }
                int sum = 0;
                foreach (var cid in node.childrenIds)
                    if (byId.TryGetValue(cid, out var c)) sum += CountLeaf(c);
                if (sum <= 0) sum = node.isLeaf ? 1 : 0;
                node.leafCount = sum;
                return sum;
            }

            if (root != null) CountLeaf(root);
            else foreach (var n in state.nodes) if (n != null) n.leafCount = n.isLeaf ? 1 : 0;
        }

        // ── Journal / 成就 / 事件 ────────────────────────────

        public static void RebuildJournal(WorkspaceState state, long now)
        {
            if (state == null) return;
            if (state.journal == null)
                state.journal = new JournalEntry { journalId = Guid.NewGuid().ToString(), workspaceId = state.workspaceId, createdAt = now };

            var j = state.journal;
            j.completedNodes = new List<string>();
            j.pendingNodes = new List<string>();
            j.blockedNodes = new List<string>();

            foreach (var n in state.nodes)
            {
                if (n == null || !n.isLeaf) continue;
                switch (n.status)
                {
                    case PointStatus.verified_complete: j.completedNodes.Add(n.nodeId); break;
                    case PointStatus.blocked: j.blockedNodes.Add(n.nodeId); break;
                    default: j.pendingNodes.Add(n.nodeId); break;
                }
            }

            int total = WorkspaceQueryService.GetLeafCount(state);
            j.summary = $"已点亮 {j.completedNodes.Count}/{total} 个观察点。";
            j.updatedAt = now;

            // 全部叶子已确认完成 → 工作区标记完成
            if (total > 0 && j.completedNodes.Count >= total && state.status == WorkspaceStatus.active)
            {
                state.status = WorkspaceStatus.completed;
                AddAchievement(state, $"完成观察目标：{state.title}", "工作区内所有观察点均已确认完成", now, null);
            }
        }

        private static void AddJournalKeyReport(WorkspaceState state, string reportId)
        {
            if (state?.journal == null || string.IsNullOrWhiteSpace(reportId)) return;
            if (state.journal.keyReports == null) state.journal.keyReports = new List<string>();
            if (!state.journal.keyReports.Contains(reportId)) state.journal.keyReports.Add(reportId);
        }

        public static void AddAchievement(WorkspaceState state, string title, string description, long now, string relatedNodeId)
        {
            if (state == null) return;
            if (state.achievements == null) state.achievements = new List<AchievementRecord>();
            state.achievements.Add(new AchievementRecord
            {
                achievementId = Guid.NewGuid().ToString(),
                title = title,
                description = description,
                unlockedAt = now,
                relatedNodeId = relatedNodeId,
            });
            if (state.journal != null)
            {
                if (state.journal.achievements == null) state.journal.achievements = new List<string>();
                state.journal.achievements.Add(title);
            }
        }

        public static void AddEvent(WorkspaceState state, WorkspaceEventType type, string summary, long now, string relatedNodeId = null)
        {
            if (state == null) return;
            if (state.eventLog == null) state.eventLog = new List<EventRecord>();
            state.eventLog.Add(new EventRecord
            {
                eventId = Guid.NewGuid().ToString(),
                eventType = type,
                timestamp = now,
                summary = summary,
                relatedNodeId = relatedNodeId,
            });
        }
    }
}
