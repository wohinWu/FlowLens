export type WorkspaceStatus = "active" | "completed" | "archived";

export type PointStatus =
  | "not_started"
  | "in_progress"
  | "candidate_complete"
  | "pending_verification"
  | "blocked"
  | "drifted"
  | "branched"
  | "verified_complete"
  | "ignored";

export type AssigneeType =
  | "unassigned"
  | "user"
  | "conversation_ai"
  | "agent_ai"
  | "external_tool";

export type AiRole =
  | "none"
  | "executor"
  | "collaborator"
  | "suggester"
  | "verifier"
  | "human_led";

export type ReportType =
  | "candidate_complete"
  | "blocked"
  | "drifted"
  | "branched"
  | "pending_verification";

export type ReportStatus =
  | "pending"
  | "superseded"
  | "expired"
  | "stale"
  | "resolved";

export type UserDecision =
  | "none"
  | "confirmed"
  | "marked_pending"
  | "marked_blocked"
  | "split_node"
  | "rebound"
  | "ignored"
  | "continued"
  | "stopped_observing";

export type CodingAgent = "Cursor" | "OpenAI Codex" | "Claude Code";

export type WorkThreadStatus =
  | "preparing"
  | "waiting_for_agent"
  | "needs_assignment"
  | "active"
  | "paused"
  | "disconnected"
  | "archived"
  | "error";

export type JourneyInitializationStatus =
  | "draft"
  | "waiting_for_agent"
  | "reviewing_map"
  | "needs_assignment"
  | "observing";

export type ConversationBindingMode =
  | "existing_conversation"
  | "new_conversation";

export type AttentionKind =
  | "focus"
  | "decision"
  | "blocker"
  | "branch"
  | "artifact"
  | "milestone";

export interface Evidence {
  sourceLabel: string;
  quote: string;
  rule: string;
  confidence: number;
}

export interface ObservationPoint {
  nodeId: string;
  workspaceId: string;
  title: string;
  description?: string;
  order: number;
  status: PointStatus;
  parentId?: string;
  childrenIds: string[];
  depth: number;
  isLeaf: boolean;
  leafCount: number;
  isEditable: boolean;
  isDeletable: boolean;
  isExpandable: boolean;
  isSuggested: boolean;
  attentionKind?: AttentionKind;
  nextAction?: string;
  completionSignal?: string;
  sourceKind?: string;
  needsUserConfirmation?: boolean;
  inferredFrom?: string;
  inferenceConfidence?: number;
  assigneeType: AssigneeType;
  toolName?: string;
  toolLink?: string;
  projectFolderPath?: string;
  aiRole: AiRole;
  notes?: string;
  evidence?: Evidence;
  protocolReady?: boolean;
  createdAt: number;
  updatedAt: number;
  reportIds: string[];
  threadIds?: string[];
}

export interface ObservationReport {
  reportId: string;
  workspaceId: string;
  nodeId: string;
  threadId?: string;
  reportType: ReportType;
  title: string;
  summary: string;
  possibleStatus: PointStatus;
  evidence?: Evidence;
  suggestedActions: string[];
  reportStatus: ReportStatus;
  userDecision: UserDecision;
  createdAt: number;
  resolvedAt?: number;
}

export interface WorkThread {
  threadId: string;
  workspaceId: string;
  title: string;
  folderPath: string;
  agent: CodingAgent;
  status: WorkThreadStatus;
  nodeIds: string[];
  protocolReady: boolean;
  bootstrapThread: boolean;
  bindingMode?: ConversationBindingMode;
  bindingStatus?: "waiting_for_agent" | "bound";
  instruction?: string;
  lastSummary?: string;
  lastActivityAt?: number;
  diagnostic?: string;
  externalContextRef?: string;
  archivedAt?: number;
  createdAt: number;
  updatedAt: number;
}

export interface ThreadAssignment {
  assignmentId: string;
  workspaceId: string;
  nodeId: string;
  threadId: string;
  role: "primary" | "supporting";
  status: "active" | "paused" | "ended";
  observationPrompt?: string;
  createdAt: number;
  endedAt?: number;
}

export interface AchievementRecord {
  achievementId: string;
  title: string;
  description?: string;
  unlockedAt: number;
  relatedNodeId?: string;
}

export interface EventRecord {
  eventId: string;
  eventType:
    | "user_action"
    | "point_status_changed"
    | "report_generated"
    | "report_resolved"
    | "reminder";
  timestamp: number;
  summary: string;
  relatedNodeId?: string;
}

export interface JournalEntry {
  journalId: string;
  workspaceId: string;
  summary: string;
  completedNodes: string[];
  pendingNodes: string[];
  blockedNodes: string[];
  keyReports: string[];
  achievements: string[];
  createdAt: number;
  updatedAt: number;
}

export interface WorkspaceState {
  schemaVersion: number;
  workspaceId: string;
  title: string;
  goal: string;
  primaryAgent?: CodingAgent;
  isDemo?: boolean;
  contextSummary?: string;
  contextSources?: string[];
  privacyScope?: string;
  initializationStatus?: JourneyInitializationStatus;
  bootstrapThreadId?: string;
  threads?: WorkThread[];
  assignments?: ThreadAssignment[];
  status: WorkspaceStatus;
  rootNodeId: string;
  createdAt: number;
  updatedAt: number;
  nodes: ObservationPoint[];
  reports: ObservationReport[];
  journal: JournalEntry;
  eventLog: EventRecord[];
  achievements: AchievementRecord[];
}

export interface ReportDto {
  report_id: string;
  workspace_id: string;
  node_id: string;
  thread_id?: string;
  report_type: ReportType;
  title: string;
  summary: string;
  possible_status: PointStatus;
  evidence?: {
    source_label?: string;
    quote?: string;
    rule?: string;
    confidence?: number;
  };
  suggested_actions?: string[];
  created_at: number;
}

export interface ThreadBootstrapResultDto {
  schema_version: 3 | 4;
  journey_id: string;
  thread_id: string;
  title: string;
  summary: string;
  initialization_status?: "ready" | "needs_user_direction";
  focuses: Array<
    SuggestedSubtaskDto & {
      local_focus_id?: string;
      status?: PointStatus;
      evidence?: string[];
    }
  >;
  open_questions?: string[];
  recent_artifacts?: string[];
  validation_warnings?: string[];
  generated_at?: number;
}

export interface ThreadBootstrapReadDto {
  status: "waiting" | "invalid" | "ready" | "needs_user_direction";
  ready: boolean;
  thread_id: string;
  result_path: string;
  error?: string;
  result?: ThreadBootstrapResultDto;
}

export interface SuggestedSubtaskDto {
  title: string;
  description: string;
  rationale?: string;
  attention_kind?: AttentionKind;
  source?: string;
  confidence?: number;
  next_action?: string;
  completion_signal?: string;
  source_kind?: "agreed_next_step" | "project_plan" | "agent_inference" | string;
  needs_user_confirmation?: boolean;
  status?: PointStatus;
}

export interface ThreadProgressDto {
  workspace_id: string;
  thread_id: string;
  status: string;
  binding_status: string;
  summary: string;
  focus_count: number;
  attention_event_count: number;
  last_activity_at: number;
  updated_at: number;
  diagnostic_count: number;
}

export interface ThreadDiagnosticDto {
  workspace_id: string;
  thread_id: string;
  code: string;
  message: string;
  event_id?: string;
  node_id?: string;
}

export interface WorkspaceBootstrapDto {
  folder_path: string;
  title: string;
  context_summary: string;
  context_sources: string[];
  top_level_entries: string[];
  git_branch?: string;
  detected_agent: CodingAgent;
  suggested_focuses: SuggestedSubtaskDto[];
  privacy_scope: string;
}

export interface Notice {
  id: string;
  tone: "info" | "success" | "warning";
  title: string;
  message?: string;
}
