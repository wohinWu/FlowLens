import type {
  ObservationPoint,
  ReportDto,
  ThreadBootstrapReadDto,
  WorkThread,
  WorkspaceBootstrapDto,
  WorkspaceState,
} from "../types";

const API_BASE = (import.meta.env.VITE_FLOWLENS_API_URL || "/api").replace(/\/$/, "");

export class ApiRequestError extends Error {
  constructor(
    message: string,
    readonly kind: "http" | "network" | "timeout",
    readonly status?: number,
  ) {
    super(message);
    this.name = "ApiRequestError";
  }
}

async function requestJson<T>(
  path: string,
  init?: RequestInit,
  timeoutMs = 8000,
): Promise<T> {
  const controller = new AbortController();
  const timer = window.setTimeout(() => controller.abort(), timeoutMs);
  try {
    let response: Response;
    try {
      response = await fetch(`${API_BASE}${path}`, {
        ...init,
        headers: {
          "Content-Type": "application/json",
          "X-FlowLens-Client": "web-flowlens",
          ...(init?.headers || {}),
        },
        signal: controller.signal,
      });
    } catch (cause) {
      if (cause instanceof DOMException && cause.name === "AbortError") {
        throw new ApiRequestError("请求本地服务超时。", "timeout");
      }
      throw new ApiRequestError("无法连接本地服务。", "network");
    }
    if (!response.ok) {
      const raw = await response.text();
      let detail = raw;
      try {
        const parsed = JSON.parse(raw) as { detail?: string };
        detail = parsed.detail || raw;
      } catch {
        // 非 JSON 错误保留原文。
      }
      throw new ApiRequestError(
        detail || `Request failed (${response.status})`,
        "http",
        response.status,
      );
    }
    return (await response.json()) as T;
  } finally {
    window.clearTimeout(timer);
  }
}

export async function checkBackend(): Promise<boolean> {
  try {
    await requestJson<{ status: string }>("/health", undefined, 1200);
    return true;
  } catch {
    return false;
  }
}

export async function chooseWorkspaceFolder(): Promise<string> {
  const result = await requestJson<{ folder_path: string }>(
    "/system/select-folder",
    { method: "POST", body: "{}" },
    120_000,
  );
  return result.folder_path;
}

export async function bootstrapWorkspace(
  folderPath: string,
): Promise<WorkspaceBootstrapDto> {
  return requestJson<WorkspaceBootstrapDto>("/workspace/bootstrap", {
    method: "POST",
    body: JSON.stringify({ folder_path: folderPath }),
  }, 15_000);
}

export async function prepareWorkThread(
  workspace: WorkspaceState,
  thread: WorkThread,
  options?: {
    bootstrapMode?: boolean;
    nodes?: ObservationPoint[];
  },
) {
  const nodes = options?.nodes || workspace.nodes.filter(
    (node) => thread.nodeIds.includes(node.nodeId),
  );
  return requestJson<{
    status: string;
    schema_version: 4;
    journey_id: string;
    thread_id: string;
    folder_path: string;
    thread_dir: string;
    created_or_updated: string[];
    instruction: string;
    bootstrap_result_path: string;
  }>("/agent/flowlens/thread", {
    method: "POST",
    body: JSON.stringify({
      journey_id: workspace.workspaceId,
      journey_title: workspace.title,
      thread_id: thread.threadId,
      thread_title: thread.title,
      folder_path: thread.folderPath,
      agent_name: thread.agent,
      context_summary: workspace.contextSummary || workspace.goal,
      context_sources: workspace.contextSources || [],
      binding_mode: thread.bindingMode || "existing_conversation",
      conversation_ref: thread.externalContextRef || "",
      focuses: nodes.map((node) => ({
        node_id: node.nodeId,
        title: node.title,
        description: node.description || "",
        next_action: node.nextAction || "",
        completion_signal: node.completionSignal || "",
        source_kind: node.sourceKind || "",
        needs_user_confirmation: Boolean(node.needsUserConfirmation),
        attention_kind: node.attentionKind || "focus",
        status: node.status,
      })),
      bootstrap_mode: Boolean(options?.bootstrapMode),
    }),
  }, 15_000);
}

export async function readWorkThreadBootstrap(
  workspaceId: string,
  threadId: string,
  folderPath: string,
): Promise<ThreadBootstrapReadDto> {
  return requestJson<ThreadBootstrapReadDto>(
    "/agent/flowlens/thread/bootstrap-result",
    {
      method: "POST",
      body: JSON.stringify({
        journey_id: workspaceId,
        thread_id: threadId,
        folder_path: folderPath,
      }),
    },
  );
}

export async function registerWorkThreadWatcher(
  workspaceId: string,
  thread: WorkThread,
) {
  return requestJson<{ status: string }>("/agent/flowlens/thread/register", {
    method: "POST",
    body: JSON.stringify({
      journey_id: workspaceId,
      thread_id: thread.threadId,
      folder_path: thread.folderPath,
      poll_interval_sec: 3,
    }),
  });
}

export async function unregisterWorkThreadWatcher(
  workspaceId: string,
  threadId: string,
) {
  return requestJson<{ status: string }>("/agent/flowlens/thread/unregister", {
    method: "POST",
    body: JSON.stringify({
      journey_id: workspaceId,
      thread_id: threadId,
    }),
  });
}

export async function createManualSighting(
  workspace: WorkspaceState,
  node: ObservationPoint,
  summaryText: string,
): Promise<ReportDto> {
  return requestJson<ReportDto>("/agent/manual-sighting", {
    method: "POST",
    body: JSON.stringify({
      workspace_id: workspace.workspaceId,
      node_id: node.nodeId,
      node_title: node.title,
      node_description: node.description || "",
      summary_text: summaryText,
    }),
  });
}

export function resolveWebSocketUrl(): string {
  const configured = import.meta.env.VITE_FLOWLENS_WS_URL || "/socket";
  if (/^wss?:\/\//.test(configured)) return configured;
  const protocol = window.location.protocol === "https:" ? "wss:" : "ws:";
  return `${protocol}//${window.location.host}${configured.startsWith("/") ? configured : `/${configured}`}`;
}
