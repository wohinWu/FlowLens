import { create } from "zustand";
import { persist } from "zustand/middleware";
import { makeDemoWorkspace } from "../data/demo";
import { makeId, unixNow } from "../lib/models";
import type {
  CodingAgent,
  ConversationBindingMode,
  Notice,
  ObservationPoint,
  ObservationReport,
  SuggestedSubtaskDto,
  ThreadAssignment,
  UserDecision,
  WorkThread,
  WorkspaceState,
} from "../types";

type BackendStatus = "connecting" | "online" | "offline";

interface FlowLensStore {
  workspaces: WorkspaceState[];
  activeWorkspaceId?: string;
  backendStatus: BackendStatus;
  notices: Notice[];
  createPendingJourney: (input: {
    title: string;
    folderPath: string;
    agent: CodingAgent;
    contextSummary: string;
    contextSources: string[];
    privacyScope: string;
    bindingMode: ConversationBindingMode;
    conversationRef?: string;
  }) => { workspaceId: string; threadId: string };
  finalizeJourneyBootstrap: (
    workspaceId: string,
    input: {
      title: string;
      summary: string;
      focuses: SuggestedSubtaskDto[];
    },
  ) => void;
  addWorkThread: (input: {
    title: string;
    folderPath: string;
    agent: CodingAgent;
    bindingMode: ConversationBindingMode;
    externalContextRef?: string;
  }) => string;
  updateWorkThread: (
    threadId: string,
    patch: Partial<
      Pick<
        WorkThread,
        | "status"
        | "protocolReady"
        | "instruction"
        | "lastSummary"
        | "nodeIds"
        | "bindingStatus"
        | "lastActivityAt"
        | "diagnostic"
      >
    >,
  ) => void;
  archiveWorkThread: (threadId: string) => void;
  assignThreadToNode: (nodeId: string, threadId?: string) => void;
  loadDemoWorkspace: () => string;
  setActiveWorkspace: (workspaceId: string) => void;
  deleteWorkspace: (workspaceId: string) => void;
  updateNode: (
    nodeId: string,
    patch: Partial<Pick<ObservationPoint, "title" | "description" | "status">>,
  ) => void;
  addChildNode: (parentId: string, title?: string, description?: string) => string;
  expandNode: (
    nodeId: string,
    drafts?: Array<{ title: string; description: string }>,
  ) => void;
  deleteNode: (nodeId: string) => void;
  bindManual: (nodeId: string) => void;
  applyIncomingReport: (report: ObservationReport) => void;
  resolveReport: (reportId: string, decision: UserDecision) => void;
  setBackendStatus: (status: BackendStatus) => void;
  addNotice: (notice: Omit<Notice, "id">) => void;
  dismissNotice: (id: string) => void;
}

function normalizeWorkspaceRelations(workspace: WorkspaceState) {
  workspace.threads ||= [];
  workspace.assignments ||= [];
  const nodeIds = new Set(workspace.nodes.map((node) => node.nodeId));
  const threadIds = new Set(workspace.threads.map((thread) => thread.threadId));
  workspace.assignments = workspace.assignments.filter(
    (assignment) =>
      nodeIds.has(assignment.nodeId) && threadIds.has(assignment.threadId),
  );

  const primaryByNode = new Map<string, ThreadAssignment>();
  const activeAssignments = [...workspace.assignments]
    .filter((assignment) => assignment.status === "active")
    .sort((left, right) => right.createdAt - left.createdAt);
  for (const assignment of activeAssignments) {
    if (assignment.role !== "primary") continue;
    if (!primaryByNode.has(assignment.nodeId)) {
      primaryByNode.set(assignment.nodeId, assignment);
      continue;
    }
    assignment.status = "ended";
    assignment.endedAt = unixNow();
  }

  for (const thread of workspace.threads) {
    thread.bindingMode ||= "existing_conversation";
    thread.bindingStatus ||= ["active", "paused", "needs_assignment"].includes(
      thread.status,
    )
      ? "bound"
      : "waiting_for_agent";
  }

  for (const node of workspace.nodes) {
    node.threadIds = workspace.assignments
      .filter(
        (assignment) =>
          assignment.nodeId === node.nodeId && assignment.status === "active",
      )
      .map((assignment) => assignment.threadId);
    const primary = primaryByNode.get(node.nodeId);
    const thread = workspace.threads.find(
      (item) => item.threadId === primary?.threadId,
    );
    if (thread) {
      node.assigneeType = "agent_ai";
      node.toolName = thread.agent;
      node.projectFolderPath = thread.folderPath;
      node.aiRole = "collaborator";
      node.protocolReady = thread.protocolReady;
    } else if (node.assigneeType === "agent_ai") {
      clearAssignee(node);
    }
  }
  for (const thread of workspace.threads) {
    thread.nodeIds = workspace.assignments
      .filter(
        (assignment) =>
          assignment.threadId === thread.threadId &&
          assignment.status === "active",
      )
      .map((assignment) => assignment.nodeId);
  }
  workspace.schemaVersion = 4;
  return workspace;
}

function activeClone(state: FlowLensStore) {
  const index = state.workspaces.findIndex(
    (workspace) => workspace.workspaceId === state.activeWorkspaceId,
  );
  if (index < 0) return null;
  const workspaces = [...state.workspaces];
  const workspace = normalizeWorkspaceRelations(
    structuredClone(workspaces[index]),
  );
  workspaces[index] = workspace;
  return { index, workspaces, workspace };
}

function addEvent(
  workspace: WorkspaceState,
  eventType:
    | "user_action"
    | "point_status_changed"
    | "report_generated"
    | "report_resolved"
    | "reminder",
  summary: string,
  relatedNodeId?: string,
) {
  workspace.eventLog.push({
    eventId: makeId("event"),
    eventType,
    timestamp: unixNow(),
    summary,
    relatedNodeId,
  });
}

function clearAssignee(node: ObservationPoint) {
  node.assigneeType = "unassigned";
  node.toolName = undefined;
  node.toolLink = undefined;
  node.projectFolderPath = undefined;
  node.aiRole = "none";
  node.protocolReady = false;
}

function assignPrimaryThread(
  workspace: WorkspaceState,
  node: ObservationPoint,
  thread: WorkThread | undefined,
  now: number,
) {
  for (const assignment of workspace.assignments || []) {
    if (assignment.nodeId === node.nodeId && assignment.status === "active") {
      assignment.status = "ended";
      assignment.endedAt = now;
    }
  }
  for (const item of workspace.threads || []) {
    item.nodeIds = item.nodeIds.filter((id) => id !== node.nodeId);
  }

  if (!thread) {
    node.threadIds = [];
    clearAssignee(node);
    return;
  }

  const assignment: ThreadAssignment = {
    assignmentId: makeId("assignment"),
    workspaceId: workspace.workspaceId,
    nodeId: node.nodeId,
    threadId: thread.threadId,
    role: "primary",
    status: "active",
    observationPrompt: `持续报告“${node.title}”中值得用户查看的观察线索。`,
    createdAt: now,
  };
  workspace.assignments = [...(workspace.assignments || []), assignment];
  thread.nodeIds = [...new Set([...thread.nodeIds, node.nodeId])];
  thread.updatedAt = now;
  if (thread.status === "needs_assignment") thread.status = "active";
  node.threadIds = [thread.threadId];
  node.assigneeType = "agent_ai";
  node.toolName = thread.agent;
  node.projectFolderPath = thread.folderPath;
  node.aiRole = "collaborator";
  node.protocolReady = thread.protocolReady;
}

function rebuildTree(workspace: WorkspaceState) {
  const byId = new Map(workspace.nodes.map((node) => [node.nodeId, node]));
  const root = byId.get(workspace.rootNodeId);
  if (!root) return;
  const queue: ObservationPoint[] = [root];
  root.depth = 0;
  while (queue.length) {
    const node = queue.shift()!;
    node.childrenIds = node.childrenIds.filter((id) => byId.has(id));
    node.isLeaf = node.childrenIds.length === 0;
    for (const childId of node.childrenIds) {
      const child = byId.get(childId)!;
      child.parentId = node.nodeId;
      child.depth = node.depth + 1;
      queue.push(child);
    }
  }
  const countLeaves = (node: ObservationPoint): number => {
    if (!node.childrenIds.length) {
      node.isLeaf = true;
      node.leafCount = 1;
      return 1;
    }
    node.isLeaf = false;
    node.leafCount = node.childrenIds.reduce(
      (sum, id) => sum + (byId.get(id) ? countLeaves(byId.get(id)!) : 0),
      0,
    );
    return node.leafCount;
  };
  countLeaves(root);
}

function rebuildJournal(workspace: WorkspaceState) {
  const completed = workspace.nodes
    .filter((node) => node.isLeaf && node.status === "verified_complete")
    .map((node) => node.nodeId);
  const pending = workspace.nodes
    .filter(
      (node) =>
        node.isLeaf &&
        ["candidate_complete", "pending_verification"].includes(node.status),
    )
    .map((node) => node.nodeId);
  const blocked = workspace.nodes
    .filter((node) =>
      ["blocked", "drifted", "branched"].includes(node.status),
    )
    .map((node) => node.nodeId);
  workspace.journal.completedNodes = completed;
  workspace.journal.pendingNodes = pending;
  workspace.journal.blockedNodes = blocked;
  workspace.journal.achievements = workspace.achievements.map(
    (achievement) => achievement.achievementId,
  );
  workspace.journal.summary = completed.length
    ? `已完成 ${completed.length} 个观察点；${pending.length} 条观察线索仍待查看。`
    : pending.length
      ? `${pending.length} 条观察线索仍在等待处理。`
      : "观察地图正在随工作形成；重要的处理和已完成观察点会记录在这里。";
  workspace.journal.updatedAt = unixNow();
}

function makePendingJourney(input: {
  title: string;
  folderPath: string;
  agent: CodingAgent;
  contextSummary: string;
  contextSources: string[];
  privacyScope: string;
  bindingMode: ConversationBindingMode;
  conversationRef?: string;
}): WorkspaceState {
  const now = unixNow();
  const workspaceId = makeId("journey");
  const rootNodeId = makeId("node_root");
  const threadId = makeId("thread");
  const root: ObservationPoint = {
    nodeId: rootNodeId,
    workspaceId,
    title: input.title,
    description: input.contextSummary,
    order: 0,
    status: "in_progress",
    childrenIds: [],
    depth: 0,
    isLeaf: false,
    leafCount: 0,
    isEditable: false,
    isDeletable: false,
    isExpandable: false,
    isSuggested: false,
    assigneeType: "unassigned",
    aiRole: "none",
    createdAt: now,
    updatedAt: now,
    reportIds: [],
    threadIds: [],
  };
  return {
    schemaVersion: 4,
    workspaceId,
    title: input.title,
    goal: input.contextSummary,
    primaryAgent: input.agent,
    contextSummary: input.contextSummary,
    contextSources: input.contextSources,
    privacyScope: input.privacyScope,
    initializationStatus: "waiting_for_agent",
    bootstrapThreadId: threadId,
    threads: [
      {
        threadId,
        workspaceId,
        title: "第一个 AI 对话",
        folderPath: input.folderPath,
        agent: input.agent,
        status: "preparing",
        nodeIds: [],
        protocolReady: false,
        bootstrapThread: true,
        bindingMode: input.bindingMode,
        bindingStatus: "waiting_for_agent",
        externalContextRef: input.conversationRef,
        createdAt: now,
        updatedAt: now,
      },
    ],
    assignments: [],
    status: "active",
    rootNodeId,
    createdAt: now,
    updatedAt: now,
    nodes: [root],
    reports: [],
    journal: {
      journalId: makeId("journal"),
      workspaceId,
      summary: "等待 AI Agent 根据已有工作生成初始观察地图。",
      completedNodes: [],
      pendingNodes: [],
      blockedNodes: [],
      keyReports: [],
      achievements: [],
      createdAt: now,
      updatedAt: now,
    },
    eventLog: [
      {
        eventId: makeId("event"),
        eventType: "user_action",
        timestamp: now,
        summary: `为观察旅程连接初始工作线程：${input.folderPath}`,
      },
    ],
    achievements: [],
  };
}

export const useFlowLensStore = create<FlowLensStore>()(
  persist(
    (set) => ({
      workspaces: [],
      activeWorkspaceId: undefined,
      backendStatus: "connecting",
      notices: [],

      createPendingJourney: (input) => {
        const workspace = makePendingJourney(input);
        const threadId = workspace.bootstrapThreadId!;
        set((state) => ({
          workspaces: [
            workspace,
            ...state.workspaces.filter(
              (item) => item.workspaceId !== workspace.workspaceId,
            ),
          ],
          activeWorkspaceId: workspace.workspaceId,
        }));
        return { workspaceId: workspace.workspaceId, threadId };
      },

      finalizeJourneyBootstrap: (workspaceId, input) =>
        set((state) => ({
          workspaces: state.workspaces.map((workspace) => {
            if (workspace.workspaceId !== workspaceId) return workspace;
            const next = structuredClone(workspace);
            const now = unixNow();
            const root = next.nodes.find(
              (node) => node.nodeId === next.rootNodeId,
            );
            if (!root) return workspace;
            const thread = next.threads?.find(
              (item) => item.threadId === next.bootstrapThreadId,
            );
            const nodes: ObservationPoint[] = input.focuses.map(
              (focus, index) => ({
                nodeId: makeId("node"),
                workspaceId,
                title: focus.title.trim(),
                description: focus.description,
                order: index,
                status: focus.status || "not_started",
                parentId: next.rootNodeId,
                childrenIds: [],
                depth: 1,
                isLeaf: true,
                leafCount: 1,
                isEditable: true,
                isDeletable: true,
                isExpandable: true,
                isSuggested: true,
                attentionKind: focus.attention_kind || "focus",
                nextAction: focus.next_action,
                completionSignal: focus.completion_signal,
                sourceKind: focus.source_kind,
                needsUserConfirmation: focus.needs_user_confirmation,
                inferredFrom: focus.source || "agent_bootstrap_result",
                inferenceConfidence: focus.confidence,
                assigneeType: "unassigned",
                aiRole: "none",
                protocolReady: false,
                createdAt: now,
                updatedAt: now,
                reportIds: [],
                threadIds: [],
              }),
            );
            root.title = input.title.trim() || next.title;
            root.description = input.summary;
            root.childrenIds = nodes.map((node) => node.nodeId);
            root.threadIds = [];
            next.nodes = [root, ...nodes];
            next.title = root.title;
            next.goal = input.summary;
            next.contextSummary = input.summary;
            next.initializationStatus = "needs_assignment";
            next.updatedAt = now;
            if (thread) {
              thread.nodeIds = [];
              thread.status = "needs_assignment";
              thread.bindingStatus = "bound";
              thread.lastSummary = input.summary;
              thread.updatedAt = now;
              next.assignments = [];
            }
            next.journal.summary =
              "初始观察地图已经确认；请把观察点分配给具体 AI 对话后再开始观察。";
            next.journal.updatedAt = now;
            addEvent(next, "user_action", "确认 AI Agent 生成的初始观察地图");
            rebuildTree(next);
            return next;
          }),
        })),

      addWorkThread: (input) => {
        const threadId = makeId("thread");
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const now = unixNow();
          const thread: WorkThread = {
            threadId,
            workspaceId: active.workspace.workspaceId,
            title: input.title,
            folderPath: input.folderPath,
            agent: input.agent,
            status: "preparing",
            nodeIds: [],
            protocolReady: false,
            bootstrapThread: false,
            bindingMode: input.bindingMode,
            bindingStatus: "waiting_for_agent",
            externalContextRef: input.externalContextRef,
            createdAt: now,
            updatedAt: now,
          };
          active.workspace.threads = [
            ...(active.workspace.threads || []),
            thread,
          ];
          active.workspace.updatedAt = now;
          addEvent(
            active.workspace,
            "user_action",
            `新增工作线程：${input.title}`,
          );
          return { workspaces: active.workspaces };
        });
        return threadId;
      },

      updateWorkThread: (threadId, patch) =>
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const thread = active.workspace.threads?.find(
            (item) => item.threadId === threadId,
          );
          if (!thread) return state;
          Object.assign(thread, patch);
          thread.updatedAt = unixNow();
          if (patch.protocolReady !== undefined) {
            for (const node of active.workspace.nodes) {
              if (node.threadIds?.includes(threadId)) {
                node.protocolReady = patch.protocolReady;
              }
            }
          }
          active.workspace.updatedAt = unixNow();
          return { workspaces: active.workspaces };
        }),

      archiveWorkThread: (threadId) =>
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const thread = active.workspace.threads?.find(
            (item) => item.threadId === threadId,
          );
          if (!thread) return state;
          const now = unixNow();
          thread.status = "archived";
          thread.archivedAt = now;
          thread.updatedAt = now;
          thread.nodeIds = [];
          for (const assignment of active.workspace.assignments || []) {
            if (assignment.threadId !== threadId || assignment.status !== "active") continue;
            assignment.status = "ended";
            assignment.endedAt = now;
          }
          for (const node of active.workspace.nodes) {
            if (!node.threadIds?.includes(threadId)) continue;
            clearAssignee(node);
            node.threadIds = [];
            node.updatedAt = now;
          }
          active.workspace.updatedAt = now;
          addEvent(active.workspace, "user_action", `移除工作线程：${thread.title}`);
          return { workspaces: active.workspaces };
        }),

      assignThreadToNode: (nodeId, threadId) =>
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const node = active.workspace.nodes.find((item) => item.nodeId === nodeId);
          if (!node || !node.isLeaf) return state;
          const thread = threadId
            ? active.workspace.threads?.find(
                (item) => item.threadId === threadId && item.status !== "archived",
              )
            : undefined;
          if (threadId && !thread) return state;
          const now = unixNow();
          assignPrimaryThread(active.workspace, node, thread, now);
          if (thread) {
            if (node.status === "not_started") node.status = "in_progress";
            active.workspace.initializationStatus = "observing";
          }
          node.updatedAt = now;
          active.workspace.updatedAt = now;
          addEvent(
            active.workspace,
            "user_action",
            thread
              ? `将“${node.title}”分配给线程“${thread.title}”`
              : `取消“${node.title}”的线程分配`,
            nodeId,
          );
          return { workspaces: active.workspaces };
        }),

      loadDemoWorkspace: () => {
        const workspace = makeDemoWorkspace();
        set((state) => ({
          workspaces: [
            workspace,
            ...state.workspaces.filter(
              (item) => item.workspaceId !== workspace.workspaceId,
            ),
          ],
          activeWorkspaceId: workspace.workspaceId,
        }));
        return workspace.workspaceId;
      },

      setActiveWorkspace: (workspaceId) =>
        set((state) => ({
          activeWorkspaceId: state.workspaces.some(
            (workspace) => workspace.workspaceId === workspaceId,
          )
            ? workspaceId
            : state.activeWorkspaceId,
        })),

      deleteWorkspace: (workspaceId) =>
        set((state) => {
          const workspaces = state.workspaces.filter(
            (workspace) => workspace.workspaceId !== workspaceId,
          );
          const activeStillExists = workspaces.some(
            (workspace) => workspace.workspaceId === state.activeWorkspaceId,
          );
          const nextActive = [...workspaces].sort(
            (a, b) => b.updatedAt - a.updatedAt,
          )[0]?.workspaceId;
          return {
            workspaces,
            activeWorkspaceId: activeStillExists
              ? state.activeWorkspaceId
              : nextActive,
          };
        }),

      updateNode: (nodeId, patch) =>
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const node = active.workspace.nodes.find((item) => item.nodeId === nodeId);
          if (!node) return state;
          Object.assign(node, patch);
          node.isSuggested = false;
          node.updatedAt = unixNow();
          active.workspace.updatedAt = unixNow();
          addEvent(
            active.workspace,
            "user_action",
            `更新观察点：${node.title}`,
            node.nodeId,
          );
          rebuildJournal(active.workspace);
          return { workspaces: active.workspaces };
        }),

      addChildNode: (parentId, title = "新的观察点", description = "") => {
        const nodeId = makeId("node");
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const parent = active.workspace.nodes.find(
            (node) => node.nodeId === parentId,
          );
          if (!parent) return state;
          const now = unixNow();
          parent.childrenIds.push(nodeId);
          parent.isLeaf = false;
          clearAssignee(parent);
          active.workspace.nodes.push({
            nodeId,
            workspaceId: active.workspace.workspaceId,
            title,
            description,
            order: parent.childrenIds.length - 1,
            status: "not_started",
            parentId,
            childrenIds: [],
            depth: parent.depth + 1,
            isLeaf: true,
            leafCount: 1,
            isEditable: true,
            isDeletable: true,
            isExpandable: true,
            isSuggested: false,
            assigneeType: "unassigned",
            aiRole: "none",
            createdAt: now,
            updatedAt: now,
            reportIds: [],
          });
          rebuildTree(active.workspace);
          active.workspace.updatedAt = now;
          addEvent(
            active.workspace,
            "user_action",
            `新增观察点：${title}`,
            nodeId,
          );
          rebuildJournal(active.workspace);
          return { workspaces: active.workspaces };
        });
        return nodeId;
      },

      expandNode: (nodeId, drafts) =>
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const node = active.workspace.nodes.find((item) => item.nodeId === nodeId);
          if (!node || !node.isLeaf) return state;
          const now = unixNow();
          const children =
            drafts?.length
              ? drafts
              : [
                  { title: `${node.title} · 步骤 1`, description: node.description || "" },
                  { title: `${node.title} · 步骤 2`, description: node.description || "" },
                ];
          node.childrenIds = [];
          node.isLeaf = false;
          node.isSuggested = false;
          node.status = "not_started";
          clearAssignee(node);
          for (const [index, draft] of children.entries()) {
            const childId = makeId("node");
            node.childrenIds.push(childId);
            active.workspace.nodes.push({
              nodeId: childId,
              workspaceId: active.workspace.workspaceId,
              title: draft.title,
              description: draft.description,
              order: index,
              status: "not_started",
              parentId: node.nodeId,
              childrenIds: [],
              depth: node.depth + 1,
              isLeaf: true,
              leafCount: 1,
              isEditable: true,
              isDeletable: true,
              isExpandable: true,
              isSuggested: true,
              assigneeType: "unassigned",
              aiRole: "none",
              createdAt: now,
              updatedAt: now,
              reportIds: [],
            });
          }
          rebuildTree(active.workspace);
          active.workspace.updatedAt = now;
          addEvent(
            active.workspace,
            "user_action",
            `拆分观察点：${node.title}`,
            node.nodeId,
          );
          rebuildJournal(active.workspace);
          return { workspaces: active.workspaces };
        }),

      deleteNode: (nodeId) =>
        set((state) => {
          const active = activeClone(state);
          if (!active || nodeId === active.workspace.rootNodeId) return state;
          const node = active.workspace.nodes.find((item) => item.nodeId === nodeId);
          if (!node || !node.isLeaf) return state;
          const parent = active.workspace.nodes.find(
            (item) => item.nodeId === node.parentId,
          );
          if (parent) parent.childrenIds = parent.childrenIds.filter((id) => id !== nodeId);
          active.workspace.nodes = active.workspace.nodes.filter(
            (item) => item.nodeId !== nodeId,
          );
          active.workspace.reports = active.workspace.reports.filter(
            (report) => report.nodeId !== nodeId,
          );
          const now = unixNow();
          for (const assignment of active.workspace.assignments || []) {
            if (assignment.nodeId === nodeId && assignment.status === "active") {
              assignment.status = "ended";
              assignment.endedAt = now;
            }
          }
          for (const thread of active.workspace.threads || []) {
            thread.nodeIds = thread.nodeIds.filter((id) => id !== nodeId);
          }
          rebuildTree(active.workspace);
          active.workspace.updatedAt = now;
          addEvent(active.workspace, "user_action", `删除观察点：${node.title}`, nodeId);
          rebuildJournal(active.workspace);
          return { workspaces: active.workspaces };
        }),

      bindManual: (nodeId) =>
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const node = active.workspace.nodes.find((item) => item.nodeId === nodeId);
          if (!node || !node.isLeaf) return state;
          const now = unixNow();
          assignPrimaryThread(active.workspace, node, undefined, now);
          node.assigneeType = "user";
          node.toolName = "手动记录";
          node.aiRole = "human_led";
          node.protocolReady = false;
          node.isSuggested = false;
          if (node.status === "not_started") node.status = "in_progress";
          node.updatedAt = now;
          active.workspace.updatedAt = now;
          addEvent(
            active.workspace,
            "user_action",
            `“${node.title}”改为手动记录`,
            nodeId,
          );
          return { workspaces: active.workspaces };
        }),

      applyIncomingReport: (report) =>
        set((state) => {
          const targetIndex = state.workspaces.findIndex(
            (workspace) => workspace.workspaceId === report.workspaceId,
          );
          if (targetIndex < 0) return state;
          const workspaces = [...state.workspaces];
          const workspace = structuredClone(workspaces[targetIndex]);
          if (workspace.reports.some((item) => item.reportId === report.reportId)) {
            return state;
          }
          for (const existing of workspace.reports) {
            if (
              existing.nodeId === report.nodeId &&
              existing.reportStatus === "pending"
            ) {
              existing.reportStatus = "superseded";
            }
          }
          workspace.reports.push({ ...report, reportStatus: "pending" });
          const reportThread = report.threadId
            ? workspace.threads?.find(
                (thread) => thread.threadId === report.threadId,
              )
            : undefined;
          const now = unixNow();
          let node = workspace.nodes.find((item) => item.nodeId === report.nodeId);
          if (!node) {
            const root = workspace.nodes.find(
              (item) => item.nodeId === workspace.rootNodeId,
            );
            node = {
              nodeId: report.nodeId,
              workspaceId: workspace.workspaceId,
              title: report.title,
              description: report.summary,
              order: root?.childrenIds.length || 0,
              status: "in_progress",
              parentId: workspace.rootNodeId,
              childrenIds: [],
              depth: 1,
              isLeaf: true,
              leafCount: 1,
              isEditable: true,
              isDeletable: true,
              isExpandable: true,
              isSuggested: true,
              attentionKind:
                report.reportType === "branched" ? "branch" : "focus",
              inferredFrom: "agent_attention_event",
              inferenceConfidence: report.evidence?.confidence,
              assigneeType: "unassigned",
              aiRole: "none",
              createdAt: now,
              updatedAt: now,
              reportIds: [],
              threadIds: [],
            };
            workspace.nodes.push(node);
            if (root && !root.childrenIds.includes(node.nodeId)) {
              root.childrenIds.push(node.nodeId);
            }
            rebuildTree(workspace);
          }
          if (node) {
            if (reportThread) {
              const currentPrimary = workspace.assignments?.find(
                (assignment) =>
                  assignment.nodeId === node!.nodeId &&
                  assignment.role === "primary" &&
                  assignment.status === "active",
              );
              if (currentPrimary?.threadId !== reportThread.threadId) {
                assignPrimaryThread(workspace, node, reportThread, now);
              }
            }
            node.reportIds = [...new Set([...node.reportIds, report.reportId])];
            if (
              report.reportType === "candidate_complete" &&
              node.status === "in_progress"
            ) {
              node.status = "candidate_complete";
            } else if (report.reportType === "blocked") {
              node.status = "blocked";
            } else if (report.reportType === "drifted") {
              node.status = "drifted";
            } else if (report.reportType === "branched") {
              node.status = "branched";
            } else if (report.reportType === "pending_verification") {
              node.status = "pending_verification";
            }
            node.updatedAt = unixNow();
          }
          workspace.updatedAt = unixNow();
          addEvent(
            workspace,
            "report_generated",
            `生成观察线索：${report.title}`,
            report.nodeId,
          );
          rebuildJournal(workspace);
          workspaces[targetIndex] = workspace;
          const notice: Notice = {
            id: makeId("notice"),
            tone: "info",
            title: "发现新的观察线索",
            message: report.title,
          };
          return {
            workspaces,
            notices: [notice, ...state.notices].slice(0, 4),
          };
        }),

      resolveReport: (reportId, decision) =>
        set((state) => {
          const active = activeClone(state);
          if (!active) return state;
          const report = active.workspace.reports.find(
            (item) => item.reportId === reportId,
          );
          if (!report) return state;
          const node = active.workspace.nodes.find(
            (item) => item.nodeId === report.nodeId,
          );
          const now = unixNow();
          report.userDecision = decision;

          if (decision === "confirmed") {
            report.reportStatus = "resolved";
            report.resolvedAt = now;
            if (node) {
              node.status =
                report.reportType === "candidate_complete"
                  ? "verified_complete"
                  : "in_progress";
              node.evidence =
                report.evidence || {
                  sourceLabel: node.toolName || node.assigneeType,
                  quote: report.summary,
                  rule: "attention_handled",
                  confidence: 1,
                };
            }
            if (!active.workspace.journal.keyReports.includes(report.reportId)) {
              active.workspace.journal.keyReports.push(report.reportId);
            }
            if (
              node &&
              !active.workspace.achievements.some(
                (achievement) =>
                  achievement.title === "完成一个观察点" &&
                  achievement.relatedNodeId === node.nodeId,
              )
            ) {
              active.workspace.achievements.push({
                achievementId: makeId("achievement"),
                title: "完成一个观察点",
                description: "你处理了一条重要观察线索，并确认这个观察点已经完成。",
                unlockedAt: now,
                relatedNodeId: node.nodeId,
              });
            }
          } else if (decision === "stopped_observing") {
            report.reportStatus = "resolved";
            report.resolvedAt = now;
            if (node) {
              node.status = "ignored";
            }
            if (!active.workspace.journal.keyReports.includes(report.reportId)) {
              active.workspace.journal.keyReports.push(report.reportId);
            }
          } else if (decision === "ignored") {
            report.reportStatus = "resolved";
            report.resolvedAt = now;
            if (node?.status === "candidate_complete") node.status = "in_progress";
          } else if (decision === "marked_pending") {
            report.reportStatus = "stale";
            report.resolvedAt = undefined;
            if (node) node.status = "pending_verification";
          } else if (decision === "marked_blocked") {
            report.reportStatus = "resolved";
            report.resolvedAt = now;
            if (node) node.status = "blocked";
          }
          if (node) node.updatedAt = now;
          active.workspace.updatedAt = now;
          addEvent(
            active.workspace,
            "report_resolved",
            `观察线索“${report.title}”的处理：${decision}`,
            report.nodeId,
          );
          rebuildJournal(active.workspace);
          const feedback: Record<UserDecision, string> = {
            confirmed: "这条观察线索已处理，相关上下文已保存到巢记。",
            marked_pending: "已留到稍后，FlowLens 会继续保持低打扰观察。",
            stopped_observing: "已停止观察这个观察点，它不再出现在当前观察范围中。",
            ignored: "这条观察线索已忽略，观察地图不会因此改变。",
            none: "",
            marked_blocked: "已标记为阻塞。",
            split_node: "",
            rebound: "",
            continued: "",
          };
          const notice: Notice = {
            id: makeId("notice"),
            tone: decision === "confirmed" ? "success" : "info",
            title: decision === "confirmed" ? "观察线索已处理" : "选择已记录",
            message: feedback[decision],
          };
          return {
            workspaces: active.workspaces,
            notices: [notice, ...state.notices].slice(0, 4),
          };
        }),

      setBackendStatus: (backendStatus) => set({ backendStatus }),

      addNotice: (notice) =>
        set((state) => ({
          notices: [{ ...notice, id: makeId("notice") }, ...state.notices].slice(
            0,
            4,
          ),
        })),

      dismissNotice: (id) =>
        set((state) => ({
          notices: state.notices.filter((notice) => notice.id !== id),
        })),
    }),
    {
      name: "flowlens-web-v4",
      partialize: (state) => ({
        workspaces: state.workspaces,
        activeWorkspaceId: state.activeWorkspaceId,
      }),
      merge: (persistedState, currentState) => {
        const persisted = persistedState as Partial<FlowLensStore>;
        return {
          ...currentState,
          ...persisted,
          backendStatus: currentState.backendStatus,
          notices: currentState.notices,
          workspaces: (persisted.workspaces || currentState.workspaces).map(
            (workspace) =>
              normalizeWorkspaceRelations(structuredClone(workspace)),
          ),
        } as FlowLensStore;
      },
    },
  ),
);

export const selectActiveWorkspace = (state: FlowLensStore) =>
  state.workspaces.find(
    (workspace) => workspace.workspaceId === state.activeWorkspaceId,
  );

export const activeThreadAssignments = (workspace: WorkspaceState) =>
  (workspace.assignments || []).filter(
    (assignment) => assignment.status === "active",
  );

