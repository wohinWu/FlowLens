from __future__ import annotations

from typing import Literal

from pydantic import BaseModel, Field

ReportType = Literal[
    "candidate_complete",
    "blocked",
    "drifted",
    "branched",
    "pending_verification",
]
PointStatus = Literal[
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
AttentionKind = Literal[
    "focus",
    "decision",
    "blocker",
    "branch",
    "artifact",
    "milestone",
]


class WorkspaceBootstrapRequest(BaseModel):
    folder_path: str = Field(min_length=1, max_length=4096)


class WorkspaceFocusPayload(BaseModel):
    node_id: str = Field(min_length=1, max_length=160)
    title: str = Field(min_length=1, max_length=500)
    description: str = Field(default="", max_length=4000)
    next_action: str = Field(default="", max_length=1000)
    completion_signal: str = Field(default="", max_length=1000)
    source_kind: str = Field(default="", max_length=80)
    needs_user_confirmation: bool = False
    attention_kind: AttentionKind = "focus"
    status: PointStatus = "in_progress"


class FlowLensThreadRequest(BaseModel):
    journey_id: str = Field(min_length=1, max_length=160)
    journey_title: str = Field(min_length=1, max_length=500)
    thread_id: str = Field(min_length=1, max_length=160)
    thread_title: str = Field(min_length=1, max_length=500)
    folder_path: str = Field(min_length=1, max_length=4096)
    agent_name: str = Field(default="OpenAI Codex", max_length=120)
    context_summary: str = Field(default="", max_length=8000)
    context_sources: list[str] = Field(default_factory=list, max_length=80)
    binding_mode: Literal["existing_conversation", "new_conversation"] = (
        "existing_conversation"
    )
    conversation_ref: str = Field(default="", max_length=500)
    focuses: list[WorkspaceFocusPayload] = Field(default_factory=list, max_length=80)
    bootstrap_mode: bool = False


class FlowLensThreadRegisterRequest(BaseModel):
    journey_id: str = Field(min_length=1, max_length=160)
    thread_id: str = Field(min_length=1, max_length=160)
    folder_path: str = Field(min_length=1, max_length=4096)
    poll_interval_sec: float = Field(default=3.0, ge=1.0, le=60.0)


class FlowLensThreadUnregisterRequest(BaseModel):
    journey_id: str = Field(min_length=1, max_length=160)
    thread_id: str = Field(min_length=1, max_length=160)


class FlowLensThreadBootstrapResultRequest(BaseModel):
    journey_id: str = Field(min_length=1, max_length=160)
    thread_id: str = Field(min_length=1, max_length=160)
    folder_path: str = Field(min_length=1, max_length=4096)


class ReportEvidence(BaseModel):
    source_label: str = ""
    quote: str = ""
    rule: str = ""
    confidence: float = Field(default=0.0, ge=0.0, le=1.0)


class ObservationReportPayload(BaseModel):
    report_id: str
    workspace_id: str
    node_id: str
    thread_id: str | None = None
    report_type: ReportType = "candidate_complete"
    title: str = ""
    summary: str = ""
    possible_status: PointStatus = "candidate_complete"
    evidence: ReportEvidence = Field(default_factory=ReportEvidence)
    suggested_actions: list[str] = Field(default_factory=list)
    created_at: int = 0


class ManualSightingRequest(BaseModel):
    workspace_id: str = Field(min_length=1, max_length=160)
    node_id: str = Field(min_length=1, max_length=160)
    node_title: str = Field(min_length=1, max_length=500)
    node_description: str = Field(default="", max_length=4000)
    summary_text: str = Field(min_length=1, max_length=5000)
