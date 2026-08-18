import {
  Archive,
  Bot,
  Clipboard,
  FolderLock,
  Link2,
  Pause,
  Play,
  Plus,
} from "lucide-react";
import { useState } from "react";
import { Navigate, useNavigate } from "react-router-dom";
import { AgentBadge } from "../components/AgentBadge";
import { AppShell } from "../components/AppShell";
import { ConceptTerm } from "../components/ConceptTerm";
import { ThreadCreateModal } from "../components/ThreadCreateModal";
import { unregisterWorkThreadWatcher } from "../lib/api";
import { copyText } from "../lib/clipboard";
import {
  activeThreadAssignments,
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import type { WorkThreadStatus } from "../types";

const statusText: Record<WorkThreadStatus, string> = {
  preparing: "正在准备观察协议",
  waiting_for_agent: "等待 AI 对话写入绑定确认",
  needs_assignment: "对话已绑定，等待分配观察点",
  active: "工作线程已启用",
  paused: "工作线程已暂停",
  disconnected: "工作线程连接已断开",
  archived: "已移除",
  error: "工作线程连接异常",
};

export function ThreadsPage() {
  const navigate = useNavigate();
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const updateWorkThread = useFlowLensStore((state) => state.updateWorkThread);
  const archiveWorkThread = useFlowLensStore((state) => state.archiveWorkThread);
  const addNotice = useFlowLensStore((state) => state.addNotice);
  const [createOpen, setCreateOpen] = useState(false);
  const [showArchived, setShowArchived] = useState(false);

  if (!workspace) return <Navigate to="/" replace />;
  const assignments = activeThreadAssignments(workspace);
  const allThreads = workspace.threads || [];
  const visibleThreads = allThreads.filter(
    (thread) => showArchived || thread.status !== "archived",
  );
  const activeCount = allThreads.filter((thread) => thread.status === "active").length;
  const waitingCount = allThreads.filter((thread) => thread.status === "waiting_for_agent").length;

  const copyInstruction = async (instruction?: string) => {
    if (!instruction) return;
    if (await copyText(instruction)) {
      addNotice({ tone: "success", title: "工作线程指令已复制" });
    } else {
      addNotice({ tone: "info", title: "请手动复制指令", message: instruction });
    }
  };

  const archive = async (threadId: string, title: string) => {
    if (!window.confirm(`从 FlowLens 中移除工作线程“${title}”？本地 .flowlens 文件会保留。`)) return;
    archiveWorkThread(threadId);
    if (!workspace.isDemo) {
      try {
        await unregisterWorkThreadWatcher(workspace.workspaceId, threadId);
      } catch {
        // 本地状态已经归档；后端离线时 watcher 会在进程结束后自然停止。
      }
    }
    addNotice({ tone: "info", title: "工作线程已从列表中移除", message: "本地观察协议和历史记录仍然保留。" });
  };

  return (
    <AppShell
      actions={<button type="button" className="button button-primary button-small" onClick={() => setCreateOpen(true)}><Plus size={16} />新增工作线程</button>}
    >
      <div className="threads-page">
        <header className="page-heading threads-heading">
          <div><p className="eyebrow">AI conversation threads</p><h1><ConceptTerm concept="workThread">工作线程</ConceptTerm></h1><p>一个工作线程对应一段连续的 AI 对话。新开对话时需要新建线程；文件夹相同并不代表对话相同。</p></div>
          <div className="thread-metrics"><span><strong>{activeCount}</strong> 个对话线程正在观察</span><span><strong>{waitingCount}</strong> 个线程等待 AI 写入绑定确认</span></div>
        </header>

        {visibleThreads.length ? (
          <div className="thread-card-grid">
            {visibleThreads.map((thread) => {
              const nodeIds = assignments.filter((assignment) => assignment.threadId === thread.threadId).map((assignment) => assignment.nodeId);
              const nodes = workspace.nodes.filter((node) => nodeIds.includes(node.nodeId));
              return (
                <article className={`thread-card thread-${thread.status}`} key={thread.threadId}>
                  <header>
                    <AgentBadge name={thread.agent} />
                    <span className={`thread-status thread-status-${thread.status}`}><span />{statusText[thread.status]}</span>
                  </header>
                  <div className="thread-card-copy"><h2>{thread.title}</h2><p>{thread.lastSummary || "这个工作线程尚未提交进展摘要。"}</p></div>
                  <div className="thread-context-ref"><Link2 size={14} />{thread.bindingMode === "new_conversation" ? "新建 AI 对话" : "已有 AI 对话"}{thread.bindingStatus === "bound" ? " · 已确认绑定" : " · 等待文件确认"}</div>
                  <div className="thread-folder"><FolderLock size={15} /><code title={thread.folderPath}>{thread.folderPath}</code></div>
                  {thread.externalContextRef ? <div className="thread-context-ref"><Link2 size={14} />{thread.externalContextRef}</div> : null}
                  {thread.lastActivityAt ? <div className="thread-context-ref">最近同步：{new Date(thread.lastActivityAt * 1000).toLocaleString("zh-CN")}</div> : null}
                  {thread.diagnostic ? <p className="goal-note warning-copy">{thread.diagnostic}</p> : null}
                  <div className="thread-assignments"><span className="field-label">负责的观察点</span>{nodes.length ? <div>{nodes.map((node) => <span key={node.nodeId}>{node.title}</span>)}</div> : <p>尚未分配，可在观察点详情中选择这个工作线程。</p>}</div>
                  <footer>
                    {thread.status === "waiting_for_agent" && thread.instruction ? <button type="button" className="button button-primary button-small" onClick={() => void copyInstruction(thread.instruction)}><Clipboard size={15} />复制绑定指令</button> : null}
                    {thread.status === "needs_assignment" ? <button type="button" className="button button-primary button-small" onClick={() => navigate("/map")}><Link2 size={15} />去分配观察点</button> : null}
                    {thread.status === "active" ? <button type="button" className="button button-secondary button-small" onClick={() => updateWorkThread(thread.threadId, { status: "paused" })}><Pause size={15} />暂停工作线程</button> : null}
                    {thread.status === "paused" ? <button type="button" className="button button-secondary button-small" onClick={() => updateWorkThread(thread.threadId, { status: "active" })}><Play size={15} />恢复工作线程</button> : null}
                    {thread.instruction && thread.status !== "archived" ? <button type="button" className="icon-button" aria-label="复制工作线程指令" onClick={() => void copyInstruction(thread.instruction)}><Clipboard size={16} /></button> : null}
                    {thread.status !== "archived" ? <button type="button" className="icon-button danger" aria-label="移除工作线程" onClick={() => void archive(thread.threadId, thread.title)}><Archive size={16} /></button> : null}
                  </footer>
                </article>
              );
            })}
          </div>
        ) : (
          <section className="thread-empty-state"><span><Bot size={28} /></span><h2>还没有工作线程</h2><p>先连接一个真实的 Codex、Cursor 或 Claude Code 工作上下文，再把它分配给观察点。</p><button type="button" className="button button-primary" onClick={() => setCreateOpen(true)}><Plus size={16} />新增第一个工作线程</button></section>
        )}
        {allThreads.some((thread) => thread.status === "archived") ? <button type="button" className="text-action thread-archive-toggle" onClick={() => setShowArchived((value) => !value)}>{showArchived ? "隐藏已移除的工作线程" : "查看已移除的工作线程"}</button> : null}
      </div>
      <ThreadCreateModal open={createOpen} onClose={() => setCreateOpen(false)} />
    </AppShell>
  );
}
