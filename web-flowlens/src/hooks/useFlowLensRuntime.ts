import { useEffect, useMemo, useRef } from "react";
import {
  checkBackend,
  registerWorkThreadWatcher,
  resolveWebSocketUrl,
  unregisterWorkThreadWatcher,
} from "../lib/api";
import { reportFromDto } from "../lib/models";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import type {
  ReportDto,
  ThreadDiagnosticDto,
  ThreadProgressDto,
  WorkThreadStatus,
} from "../types";

export function useFlowLensRuntime() {
  const applyIncomingReport = useFlowLensStore(
    (state) => state.applyIncomingReport,
  );
  const setBackendStatus = useFlowLensStore(
    (state) => state.setBackendStatus,
  );
  const updateWorkThread = useFlowLensStore((state) => state.updateWorkThread);
  const addNotice = useFlowLensStore((state) => state.addNotice);
  const activeWorkspace = useFlowLensStore(selectActiveWorkspace);
  const backendStatus = useFlowLensStore((state) => state.backendStatus);
  const synced = useRef(
    new Map<string, { workspaceId: string; threadId: string }>(),
  );

  useEffect(() => {
    let disposed = false;
    let socket: WebSocket | undefined;
    let reconnectTimer = 0;
    let heartbeatTimer = 0;
    let attempt = 0;

    const scheduleReconnect = () => {
      if (disposed) return;
      const delay = Math.min(15_000, 1000 * 2 ** attempt);
      attempt += 1;
      reconnectTimer = window.setTimeout(connect, delay);
    };

    const connect = async () => {
      if (disposed) return;
      const healthy = await checkBackend();
      if (disposed) return;
      if (!healthy) {
        setBackendStatus("offline");
        scheduleReconnect();
        return;
      }
      socket = new WebSocket(resolveWebSocketUrl());
      socket.onopen = () => {
        attempt = 0;
        setBackendStatus("online");
        heartbeatTimer = window.setInterval(() => {
          if (socket?.readyState === WebSocket.OPEN) socket.send("ping");
        }, 20_000);
      };
      socket.onmessage = (event) => {
        try {
          const message = JSON.parse(String(event.data)) as {
            type?: string;
            report?: ReportDto;
            thread?: ThreadProgressDto;
            diagnostic?: ThreadDiagnosticDto;
          };
          if (message.type === "observation_report" && message.report) {
            applyIncomingReport(reportFromDto(message.report));
          } else if (message.type === "thread_progress" && message.thread) {
            const progress = message.thread;
            let status: WorkThreadStatus = "active";
            if (progress.binding_status !== "bound") status = "waiting_for_agent";
            else if (progress.status === "needs_assignment" || progress.focus_count === 0) {
              status = "needs_assignment";
            } else if (progress.status === "paused") status = "paused";
            updateWorkThread(progress.thread_id, {
              status,
              bindingStatus:
                progress.binding_status === "bound" ? "bound" : "waiting_for_agent",
              lastSummary: progress.summary,
              lastActivityAt: progress.last_activity_at,
              diagnostic: progress.diagnostic_count ? "协议存在需要处理的问题" : undefined,
            });
          } else if (message.type === "thread_diagnostic" && message.diagnostic) {
            updateWorkThread(message.diagnostic.thread_id, {
              diagnostic: message.diagnostic.message,
            });
            addNotice({
              tone: "warning",
              title: "工作线程协议需要检查",
              message: message.diagnostic.message,
            });
          }
        } catch {
          // 不认识的消息不影响观察连接。
        }
      };
      socket.onerror = () => socket?.close();
      socket.onclose = () => {
        window.clearInterval(heartbeatTimer);
        if (disposed) return;
        setBackendStatus("offline");
        scheduleReconnect();
      };
    };

    setBackendStatus("connecting");
    void connect();
    return () => {
      disposed = true;
      window.clearTimeout(reconnectTimer);
      window.clearInterval(heartbeatTimer);
      socket?.close();
    };
  }, [addNotice, applyIncomingReport, setBackendStatus, updateWorkThread]);

  const watcherKeys = useMemo(
    () => {
      if (!activeWorkspace || activeWorkspace.isDemo) return [];
      return (activeWorkspace.threads || [])
        .filter(
          (thread) =>
            thread.protocolReady &&
            !["paused", "archived", "error"].includes(thread.status),
        )
        .map(
          (thread) =>
            `${activeWorkspace.workspaceId}:thread:${thread.threadId}:${thread.folderPath}`,
        );
    },
    [activeWorkspace],
  );

  useEffect(() => {
    if (backendStatus !== "online") synced.current.clear();
  }, [backendStatus]);

  useEffect(() => {
    const desiredKeys = new Set(watcherKeys);
    for (const [key, registration] of synced.current) {
      if (desiredKeys.has(key)) continue;
      synced.current.delete(key);
      if (backendStatus === "online") {
        void unregisterWorkThreadWatcher(
          registration.workspaceId,
          registration.threadId,
        ).catch(() => {
          // 后端离线或已停止时无需阻塞当前旅程切换。
        });
      }
    }
    if (
      !activeWorkspace ||
      backendStatus !== "online" ||
      !watcherKeys.length
    ) {
      return;
    }
    let disposed = false;
    for (const thread of activeWorkspace.threads || []) {
      if (
        !thread.protocolReady ||
        ["paused", "archived", "error"].includes(thread.status)
      ) continue;
      const key = `${activeWorkspace.workspaceId}:thread:${thread.threadId}:${thread.folderPath}`;
      if (synced.current.has(key)) continue;
      synced.current.set(key, {
        workspaceId: activeWorkspace.workspaceId,
        threadId: thread.threadId,
      });
      void registerWorkThreadWatcher(activeWorkspace.workspaceId, thread).catch(
        () => {
          if (!disposed) {
            window.setTimeout(() => synced.current.delete(key), 15_000);
          }
        },
      );
    }
    return () => {
      disposed = true;
    };
  }, [
    activeWorkspace,
    backendStatus,
    watcherKeys,
  ]);

  useEffect(
    () => () => {
      if (backendStatus !== "online") return;
      for (const registration of synced.current.values()) {
        void unregisterWorkThreadWatcher(
          registration.workspaceId,
          registration.threadId,
        ).catch(() => {
          // 应用关闭时采用尽力注销，不阻塞卸载。
        });
      }
      synced.current.clear();
    },
    [backendStatus],
  );
}
