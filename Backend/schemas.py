from __future__ import annotations

from typing import Any, Literal

from pydantic import BaseModel, Field, HttpUrl


class StartSessionRequest(BaseModel):
    url: HttpUrl


class AvailableRole(BaseModel):
    role_id: str
    name: str


class TaskDecompositionContext(BaseModel):
    journey_name: str
    journey_goal: str
    parent_node_title: str
    parent_node_description: str = ""
    existing_sibling_titles: list[str] = Field(default_factory=list)
    available_roles: list[AvailableRole] = Field(default_factory=list)


class TaskDecompositionUserInput(BaseModel):
    raw_description: str


class TaskDecompositionConstraints(BaseModel):
    target_subtask_count_min: int = 2
    target_subtask_count_max: int = 3
    language: str = "zh-CN"


class TaskDecompositionJobRequest(BaseModel):
    request_id: str
    journey_id: str
    parent_node_id: str
    context: TaskDecompositionContext
    user_input: TaskDecompositionUserInput
    constraints: TaskDecompositionConstraints = Field(default_factory=TaskDecompositionConstraints)


class ProgressNode(BaseModel):
    node_id: str
    title: str
    description: str = ""
    status: str
    assigned_role_id: str | None = None


class ProgressRole(BaseModel):
    role_id: str
    name: str


class ConversationMessage(BaseModel):
    message_id: str
    speaker: Literal["user", "assistant"]
    text: str
    timestamp: int


class ConversationWindow(BaseModel):
    window_id: str
    captured_at: int
    messages: list[ConversationMessage] = Field(default_factory=list)


class ProgressRules(BaseModel):
    min_confidence_to_mark_progress: float = 0.65
    min_confidence_to_mark_completion: float = 0.85
    language: str = "zh-CN"


class ProgressEvaluationJobRequest(BaseModel):
    request_id: str
    journey_id: str
    node: ProgressNode
    role: ProgressRole
    conversation_window: ConversationWindow
    rules: ProgressRules = Field(default_factory=ProgressRules)


class ProgressContextBindRequest(BaseModel):
    # 用于“会话级上下文绑定”：告诉后端当前要判定哪个子任务。
    journey_id: str
    node: ProgressNode
    role: ProgressRole
    rules: ProgressRules = Field(default_factory=ProgressRules)
    window_id: str = "playwright_chat_window_01"


JobStatus = Literal["queued", "running", "succeeded", "failed"]
JobType = Literal["task_decomposition", "progress_evaluation"]


class JobAcceptedResponse(BaseModel):
    job_id: str
    job_type: JobType
    status: JobStatus
    created_at: int


class SuggestedSubtask(BaseModel):
    title: str
    description: str
    rationale: str


class ResultMeta(BaseModel):
    model_name: str
    generated_at: int | None = None
    evaluated_at: int | None = None


class EvidenceResult(BaseModel):
    source_role_id: str
    quote: str
    rule: str
    confidence: float


class TaskDecompositionResult(BaseModel):
    parent_node_id: str
    suggested_subtasks: list[SuggestedSubtask]
    meta: ResultMeta


class ProgressEvaluationResult(BaseModel):
    node_id: str
    progress_detected: bool
    completion_detected: bool
    progress_kind: Literal["none", "weak", "substantial"]
    confidence: float
    evidence: EvidenceResult
    summary: str
    suggested_actions: list[str]
    meta: ResultMeta


class JobError(BaseModel):
    code: str
    message: str
    details: Any = None


class JobStatusResponse(BaseModel):
    job_id: str
    job_type: JobType
    status: JobStatus
    created_at: int
    updated_at: int
    result: dict[str, Any] | None = None
    error: JobError | None = None


# ============================================================
# FlowLens 新增模型
# ============================================================

PointStatusStr = Literal[
    "not_started",
    "in_progress",
    "candidate_complete",
    "pending_verification",
    "blocked",
    "drifted",
    "branched",
    "verified_complete",
    "ignored",
]

ReportTypeStr = Literal[
    "candidate_complete",
    "blocked",
    "drifted",
    "branched",
    "pending_verification",
]


class GeneratePointsRequest(BaseModel):
    """今日目标输入页 -> 生成候选观察点（内部复用任务拆分）。"""

    workspace_id: str
    title: str
    goal: str
    parent_node_id: str = "root"
    target_count_min: int = 3
    target_count_max: int = 3
    language: str = "zh-CN"


class ReportEvidence(BaseModel):
    source_label: str = ""
    quote: str = ""
    rule: str = ""
    confidence: float = 0.0


class ObservationReportPayload(BaseModel):
    report_id: str
    workspace_id: str
    node_id: str
    report_type: ReportTypeStr = "candidate_complete"
    title: str = ""
    summary: str = ""
    possible_status: PointStatusStr = "candidate_complete"
    evidence: ReportEvidence = Field(default_factory=ReportEvidence)
    suggested_actions: list[str] = Field(default_factory=list)
    created_at: int = 0


class FlowLensRegisterRequest(BaseModel):
    """登记某观察点绑定的项目文件夹（agent_ai 路径）。"""

    workspace_id: str
    node_id: str
    node_title: str = ""
    node_description: str = ""
    folder_path: str
    poll_interval_sec: float = 3.0


class FlowLensUnregisterRequest(BaseModel):
    workspace_id: str
    node_id: str


class FlowLensSkillRequest(BaseModel):
    """在目标项目文件夹生成 .flowlens/* 与 SKILL.md。"""

    workspace_id: str
    node_id: str
    node_title: str = ""
    node_description: str = ""
    folder_path: str
    register_watch: bool = True
    poll_interval_sec: float = 3.0


class ManualSightingRequest(BaseModel):
    """手动粘贴摘要 -> 生成候选观鸟报告。"""

    workspace_id: str
    node_id: str
    node_title: str
    node_description: str = ""
    summary_text: str
    rules: ProgressRules = Field(default_factory=ProgressRules)
