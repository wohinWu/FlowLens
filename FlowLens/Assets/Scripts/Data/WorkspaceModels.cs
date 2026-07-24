// ============================================================
// WorkspaceModels.cs
// FlowLens 数据模型（对应 功能需求文档.md §8 数据结构需求）
//
// 设计说明：
//   · Workspace = 一次观察工作区（对应旧 JourneyState）
//   · ObservationPoint = 观察点（对应旧 RoadmapNode），保留 根/非叶/叶 树结构
//   · 执行者(assignee)信息内嵌在叶子观察点上（不再使用独立 Role 实体）
//   · ObservationReport = 观鸟报告（对应旧 Agent map_update_proposal/reminder）
//   · JournalEntry / AchievementRecord = 巢记与成就
//
//   状态枚举说明（对应校验清单第 2 条）：
//   UI 主要展示 4 态（not_started / in_progress / candidate_complete / verified_complete），
//   但数据层保留 9 态以支持 blocked / drifted / branched / pending_verification / ignored。
//
//   JSON 库：沿用 Newtonsoft.Json（通过 com.unity.nuget.newtonsoft-json 提供），
//   枚举统一以字符串序列化，与需求文档 enum 值对齐。
// ============================================================

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace FlowLens.Data
{
    // ──────────────────────────────────────────────────────────
    // 枚举（全部以字符串序列化）
    // ──────────────────────────────────────────────────────────

    /// <summary>工作区整体状态</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum WorkspaceStatus
    {
        active,
        completed,
        archived
    }

    /// <summary>观察点状态（数据层 9 态；UI 主要展示前 4 态）</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum PointStatus
    {
        not_started,
        in_progress,
        candidate_complete,
        pending_verification,
        blocked,
        drifted,
        branched,
        verified_complete,
        ignored
    }

    /// <summary>执行者类型</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum AssigneeType
    {
        unassigned,
        user,
        conversation_ai,
        agent_ai,
        external_tool
    }

    /// <summary>AI 在该节点上的角色定位（可选，MVP 可不在 UI 强制设置）</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum AiRole
    {
        none,
        executor,
        collaborator,
        suggester,
        verifier,
        human_led
    }

    /// <summary>报告类型</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum ReportType
    {
        candidate_complete,
        blocked,
        drifted,
        branched,
        pending_verification
    }

    /// <summary>报告处理状态（状态机）</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum ReportStatus
    {
        pending,
        superseded,
        expired,
        stale,
        resolved
    }

    /// <summary>用户对报告的裁决</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum UserDecision
    {
        none,
        confirmed,
        marked_pending,
        marked_blocked,
        split_node,
        rebound,
        ignored,
        continued,
        stopped_observing
    }

    /// <summary>事件日志类型</summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum WorkspaceEventType
    {
        user_action,
        point_status_changed,
        report_generated,
        report_resolved,
        reminder
    }

    // ──────────────────────────────────────────────────────────
    // 子对象
    // ──────────────────────────────────────────────────────────

    /// <summary>系统判断的证据片段</summary>
    [Serializable]
    public class Evidence
    {
        /// <summary>证据来源标签（工具名/角色名）</summary>
        public string sourceLabel = string.Empty;

        /// <summary>原文引用</summary>
        public string quote = string.Empty;

        /// <summary>触发规则名</summary>
        public string rule = string.Empty;

        /// <summary>置信度 [0,1]</summary>
        public float confidence;
    }

    /// <summary>单个观察点（树节点）</summary>
    [Serializable]
    public class ObservationPoint
    {
        public string nodeId;
        public string workspaceId;
        public string title;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string description;

        public int order;
        public PointStatus status = PointStatus.not_started;

        // ── 树结构字段 ──
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string parentId;

        public List<string> childrenIds = new List<string>();
        public int depth;
        public bool isLeaf = true;
        public int leafCount = 1;

        public bool isEditable = true;
        public bool isDeletable = true;
        public bool isExpandable = true;

        /// <summary>
        /// 系统建议、用户尚未确认的观察点（地图上以「鸟影」候选态呈现）。
        /// 一旦用户编辑/重命名/拆分/绑定执行者/改状态，即视为已确认（置 false）。
        /// </summary>
        public bool isSuggested;

        // ── 执行者绑定（仅叶子节点有意义）──
        public AssigneeType assigneeType = AssigneeType.unassigned;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string toolName;

        /// <summary>对话链接 URL（conversation_ai）</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string toolLink;

        /// <summary>项目文件夹路径（agent_ai）</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string projectFolderPath;

        public AiRole aiRole = AiRole.none;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string verificationCriteria;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string notes;

        /// <summary>最近一次（被确认的）完成证据</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public Evidence evidence;

        public long createdAt;
        public long updatedAt;

        /// <summary>关联报告 ID</summary>
        public List<string> reportIds = new List<string>();

        [JsonIgnore]
        public bool HasAssignee => assigneeType != AssigneeType.unassigned;

        [JsonIgnore]
        public bool IsObservable => isLeaf && HasAssignee;
    }

    /// <summary>观鸟报告</summary>
    [Serializable]
    public class ObservationReport
    {
        public string reportId;
        public string workspaceId;
        public string nodeId;

        public ReportType reportType = ReportType.candidate_complete;

        public string title = string.Empty;

        /// <summary>当前观察结果</summary>
        public string summary = string.Empty;

        /// <summary>可能的任务状态（候选）</summary>
        public PointStatus possibleStatus = PointStatus.candidate_complete;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public Evidence evidence;

        public List<string> suggestedActions = new List<string>();

        public ReportStatus reportStatus = ReportStatus.pending;
        public UserDecision userDecision = UserDecision.none;

        public long createdAt;
        public long resolvedAt;
    }

    /// <summary>成就记录</summary>
    [Serializable]
    public class AchievementRecord
    {
        public string achievementId;
        public string title;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string description;

        public long unlockedAt;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string relatedNodeId;
    }

    /// <summary>事件日志条目</summary>
    [Serializable]
    public class EventRecord
    {
        public string eventId;
        public WorkspaceEventType eventType;
        public long timestamp;
        public string summary;

        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string relatedNodeId;
    }

    /// <summary>巢记摘要（与 workspace 一一对应）</summary>
    [Serializable]
    public class JournalEntry
    {
        public string journalId;
        public string workspaceId;
        public string summary = string.Empty;
        public List<string> completedNodes = new List<string>();
        public List<string> pendingNodes = new List<string>();
        public List<string> blockedNodes = new List<string>();
        public List<string> keyReports = new List<string>();
        public List<string> achievements = new List<string>();
        public long createdAt;
        public long updatedAt;
    }

    // ──────────────────────────────────────────────────────────
    // 根对象
    // ──────────────────────────────────────────────────────────

    /// <summary>一次观察工作区的完整状态</summary>
    [Serializable]
    public class WorkspaceState
    {
        public int schemaVersion = 1;

        public string workspaceId;
        public string title;
        public string goal;
        public WorkspaceStatus status = WorkspaceStatus.active;

        public string rootNodeId;

        public long createdAt;
        public long updatedAt;

        public List<ObservationPoint> nodes = new List<ObservationPoint>();
        public List<ObservationReport> reports = new List<ObservationReport>();
        public JournalEntry journal = new JournalEntry();
        public List<EventRecord> eventLog = new List<EventRecord>();
        public List<AchievementRecord> achievements = new List<AchievementRecord>();
    }

    // ──────────────────────────────────────────────────────────
    // 工作区索引（供 Nest Journal 列出历史工作区并恢复）
    // ──────────────────────────────────────────────────────────

    [Serializable]
    public class WorkspaceIndexEntry
    {
        public string workspaceId;
        public string title;
        public string goal;
        public WorkspaceStatus status;
        public long createdAt;
        public long updatedAt;
        public int leafCount;
        public int verifiedCount;
    }

    [Serializable]
    public class WorkspaceIndex
    {
        public List<WorkspaceIndexEntry> workspaces = new List<WorkspaceIndexEntry>();
    }

    // ──────────────────────────────────────────────────────────
    // 校验
    // ──────────────────────────────────────────────────────────

    public class ValidationResult
    {
        public bool IsValid;
        public List<string> Errors = new List<string>();

        public override string ToString() =>
            IsValid ? "Validation passed" : $"Validation failed ({Errors.Count}):\n" + string.Join("\n", Errors);
    }

    /// <summary>轻量运行时校验器（required / 树一致性 / 叶子约束）。</summary>
    public static class WorkspaceValidator
    {
        public static ValidationResult Validate(WorkspaceState state)
        {
            var result = new ValidationResult();
            if (state == null)
            {
                result.Errors.Add("WorkspaceState is null");
                return result;
            }

            RequireNonEmpty(result, state.workspaceId, "workspaceId");
            RequireNonEmpty(result, state.title, "title");
            RequireNonEmpty(result, state.goal, "goal");
            if (state.createdAt <= 0) result.Errors.Add("createdAt must be > 0");

            if (state.nodes == null || state.nodes.Count == 0)
            {
                result.Errors.Add("nodes cannot be empty");
                result.IsValid = false;
                return result;
            }

            var byId = new Dictionary<string, ObservationPoint>(StringComparer.Ordinal);
            foreach (var n in state.nodes)
            {
                if (n == null || string.IsNullOrWhiteSpace(n.nodeId))
                {
                    result.Errors.Add("node with empty nodeId");
                    continue;
                }
                if (!byId.TryAdd(n.nodeId, n))
                    result.Errors.Add($"Duplicate nodeId: {n.nodeId}");
            }

            if (string.IsNullOrWhiteSpace(state.rootNodeId))
                result.Errors.Add("rootNodeId cannot be empty");
            else if (!byId.ContainsKey(state.rootNodeId))
                result.Errors.Add($"rootNodeId {state.rootNodeId} not found");

            int rootCount = 0;
            foreach (var n in state.nodes)
            {
                if (n == null || string.IsNullOrWhiteSpace(n.nodeId)) continue;
                if (string.IsNullOrWhiteSpace(n.parentId)) rootCount++;

                if (!string.IsNullOrWhiteSpace(n.parentId) && !byId.ContainsKey(n.parentId))
                    result.Errors.Add($"node {n.nodeId} has missing parentId {n.parentId}");

                if ((n.childrenIds == null || n.childrenIds.Count == 0) && !n.isLeaf)
                    result.Errors.Add($"node {n.nodeId} has no children but isLeaf=false");

                // 非叶子不应绑定执行者
                if (!n.isLeaf && n.assigneeType != AssigneeType.unassigned)
                    result.Errors.Add($"non-leaf node {n.nodeId} must not bind assignee");
            }

            if (rootCount != 1)
                result.Errors.Add($"There must be exactly one root (parentId empty), got {rootCount}");

            result.IsValid = result.Errors.Count == 0;
            return result;
        }

        private static void RequireNonEmpty(ValidationResult r, string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value))
                r.Errors.Add($"{field} cannot be empty");
        }
    }
}
