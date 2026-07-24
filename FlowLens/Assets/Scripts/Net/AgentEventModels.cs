// ============================================================
// AgentEventModels.cs
// 与 Backend 通信的 DTO（字段名与后端 JSON 的 snake_case 对齐）。
// 反序列化使用 Newtonsoft.Json。
// ============================================================

using System.Collections.Generic;

namespace FlowLens.Net
{
    // ── WebSocket 信封 ───────────────────────────────────────

    /// <summary>WS 消息通用信封，先读 type 再分发。</summary>
    public class WsEnvelope
    {
        public string type;
    }

    /// <summary>type == "observation_report" 的报告消息。</summary>
    public class ObservationReportMessage
    {
        public string type;
        public ReportDto report;
    }

    public class ReportEvidenceDto
    {
        public string source_label;
        public string quote;
        public string rule;
        public float confidence;
    }

    public class ReportDto
    {
        public string report_id;
        public string workspace_id;
        public string node_id;
        public string report_type;
        public string title;
        public string summary;
        public string possible_status;
        public ReportEvidenceDto evidence;
        public List<string> suggested_actions;
        public long created_at;
    }

    // ── HTTP：任务拆分 / 生成观察点 ──────────────────────────

    public class GeneratePointsRequestDto
    {
        public string workspace_id;
        public string title;
        public string goal;
        public string parent_node_id = "root";
        public int target_count_min = 3;
        public int target_count_max = 3;
        public string language = "zh-CN";
    }

    public class JobAcceptedDto
    {
        public string job_id;
        public string job_type;
        public string status;
        public long created_at;
    }

    public class DecomposedSubtaskDto
    {
        public string title;
        public string description;
        public string rationale;
    }

    public class TaskDecompositionResultDto
    {
        public string parent_node_id;
        public List<DecomposedSubtaskDto> suggested_subtasks;
    }

    public class JobStatusDto
    {
        public string job_id;
        public string job_type;
        public string status;
        public TaskDecompositionResultDto result;
    }

    // ── HTTP：绑定 / Skill / 手动报告 ────────────────────────

    public class FlowLensSkillRequestDto
    {
        public string workspace_id;
        public string node_id;
        public string node_title;
        public string node_description;
        public string folder_path;
        public bool register_watch = true;
        public float poll_interval_sec = 3.0f;
    }

    public class FlowLensRegisterRequestDto
    {
        public string workspace_id;
        public string node_id;
        public string node_title;
        public string node_description;
        public string folder_path;
        public float poll_interval_sec = 3.0f;
    }

    public class FlowLensUnregisterRequestDto
    {
        public string workspace_id;
        public string node_id;
    }

    public class ManualSightingRequestDto
    {
        public string workspace_id;
        public string node_id;
        public string node_title;
        public string node_description;
        public string summary_text;
    }

    public class StartSessionRequestDto
    {
        public string url;
    }
}
