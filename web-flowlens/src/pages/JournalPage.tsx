import {
  ArrowLeft,
  ArrowRight,
  Award,
  BookOpen,
  CalendarDays,
  CheckCircle2,
  Clock3,
  Map,
  NotebookTabs,
  Trash2,
} from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";
import { AppShell } from "../components/AppShell";
import { ConceptTerm } from "../components/ConceptTerm";
import { Modal } from "../components/Modal";
import { unregisterWorkThreadWatcher } from "../lib/api";
import { formatDate } from "../lib/format";
import { useFlowLensStore } from "../store/useFlowLensStore";

export function JournalPage() {
  const navigate = useNavigate();
  const workspaces = useFlowLensStore((state) => state.workspaces);
  const activeWorkspaceId = useFlowLensStore(
    (state) => state.activeWorkspaceId,
  );
  const setActiveWorkspace = useFlowLensStore(
    (state) => state.setActiveWorkspace,
  );
  const deleteWorkspace = useFlowLensStore((state) => state.deleteWorkspace);
  const addNotice = useFlowLensStore((state) => state.addNotice);
  const backendStatus = useFlowLensStore((state) => state.backendStatus);
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [deleting, setDeleting] = useState(false);
  const sorted = useMemo(
    () => [...workspaces].sort((a, b) => b.updatedAt - a.updatedAt),
    [workspaces],
  );
  const initialIndex = Math.max(
    0,
    sorted.findIndex((workspace) => workspace.workspaceId === activeWorkspaceId),
  );
  const [index, setIndex] = useState(initialIndex);
  useEffect(() => {
    const activeIndex = sorted.findIndex(
      (workspace) => workspace.workspaceId === activeWorkspaceId,
    );
    if (activeIndex >= 0) setIndex(activeIndex);
  }, [activeWorkspaceId, sorted]);
  useEffect(() => {
    if (index >= sorted.length) setIndex(Math.max(0, sorted.length - 1));
  }, [index, sorted.length]);
  const workspace = sorted[index];
  const leaves = workspace?.nodes.filter((node) => node.isLeaf) || [];
  const completed =
    workspace?.journal.completedNodes
      .map((id) => workspace.nodes.find((node) => node.nodeId === id))
      .filter(Boolean) || [];
  const keyReports =
    workspace?.journal.keyReports
      .map((id) => workspace.reports.find((report) => report.reportId === id))
      .filter(Boolean) || [];

  const confirmDelete = async () => {
    if (!workspace || deleting) return;
    setDeleting(true);
    const target = workspace;
    const cleanup = target.isDemo
      ? []
      : (target.threads || []).map((thread) =>
          unregisterWorkThreadWatcher(target.workspaceId, thread.threadId),
        );
    const results =
      backendStatus === "online" ? await Promise.allSettled(cleanup) : [];
    const cleanupFailed =
      backendStatus !== "online" ||
      results.some((result) => result.status === "rejected");
    deleteWorkspace(target.workspaceId);
    setDeleteOpen(false);
    setDeleting(false);
    addNotice({
      tone: "success",
      title: "观察旅程已删除",
      message: cleanupFailed
        ? "浏览器记录已移除；本地服务离线，项目文件与 .flowlens 文件均未改动。"
        : "观察旅程、观察地图和观察线索记录已从此浏览器移除；项目文件与 .flowlens 文件未改动。",
    });
  };

  return (
    <AppShell>
      <div className="journal-page">
        <header className="page-heading journal-heading">
          <div>
            <p className="eyebrow">Nest journal</p>
            <h1><ConceptTerm concept="nestJournal" /></h1>
            <p>这里保存重要处理、完成记录和方向变化，而不是智能助手的执行流水账。</p>
          </div>
          <span className="journal-count">
            <NotebookTabs size={18} />
            {sorted.length} 个观察旅程
          </span>
        </header>
        {workspace ? (
          <>
            <div className="book-wrap">
              <div className="book-shadow" />
              <article className="book-spread">
                <section className="book-page book-left-page">
                  <span className="page-label">Observation overview</span>
                  <h2>{workspace.title}</h2>
                  <p className="book-goal">
                    {workspace.contextSummary || workspace.goal}
                  </p>
                  <div className="book-progress">
                    <div>
                      <strong>{completed.length}</strong>
                      <span>/ {leaves.length} 已完成</span>
                    </div>
                    <div className="progress-track">
                      <span
                        style={{
                          width: `${leaves.length ? (completed.length / leaves.length) * 100 : 0}%`,
                        }}
                      />
                    </div>
                  </div>
                  <dl className="book-meta">
                    <div>
                      <dt>
                        <CalendarDays size={15} />
                        开始
                      </dt>
                      <dd>{formatDate(workspace.createdAt)}</dd>
                    </div>
                    <div>
                      <dt>
                        <Clock3 size={15} />
                        最近更新
                      </dt>
                      <dd>{formatDate(workspace.updatedAt)}</dd>
                    </div>
                    <div>
                      <dt>
                        <BookOpen size={15} />
                        状态
                      </dt>
                      <dd>
                        {workspace.status === "completed"
                          ? "已完成"
                          : workspace.status === "archived"
                            ? "已归档"
                            : "进行中"}
                      </dd>
                    </div>
                  </dl>
                  <div className="book-page-number">栖点 · {index + 1}</div>
                </section>
                <span className="book-binding" aria-hidden="true">
                  {Array.from({ length: 9 }).map((_, bindingIndex) => (
                    <i key={bindingIndex} />
                  ))}
                </span>
                <section className="book-page book-right-page">
                  <span className="page-label">Completed observation points</span>
                  <h3>{workspace.journal.summary}</h3>
                  <div className="journal-list">
                    {completed.length ? (
                      completed.map((node) => (
                        <div key={node!.nodeId}>
                          <span className="journal-check">
                            <CheckCircle2 size={17} />
                          </span>
                          <span>
                            <strong>{node!.title}</strong>
                            <small>
                              观察点已由你标记为完成
                              {node!.evidence?.sourceLabel
                                ? ` · ${node!.evidence.sourceLabel}`
                                : ""}
                            </small>
                          </span>
                        </div>
                      ))
                    ) : (
                      <div className="journal-empty-inline">
                        <span className="bird-shadow">◒</span>
                        <span>
                          <strong>还没有已完成的观察点</strong>
                          <small>处理重要变化或完成观察点后，记录会出现在这里。</small>
                        </span>
                      </div>
                    )}
                  </div>
                  {workspace.achievements.length ? (
                    <div className="achievement-strip">
                      <Award size={20} />
                      <span>
                        <small>本次成就</small>
                        <strong>
                          {workspace.achievements
                            .map((achievement) => achievement.title)
                            .join(" · ")}
                        </strong>
                      </span>
                    </div>
                  ) : null}
                  {keyReports.length ? (
                    <p className="archived-report-note">
                      已归档 {keyReports.length} 条关键观察线索，保留你的处理轨迹。
                    </p>
                  ) : null}
                  <div className="book-page-number">Nest journal</div>
                </section>
              </article>
            </div>
            <footer className="journal-pager">
              <button
                type="button"
                className="button button-ghost"
                disabled={index === 0}
                onClick={() => setIndex((value) => Math.max(0, value - 1))}
              >
                <ArrowLeft size={17} />
                上一页
              </button>
              <div>
                <span>
                  第 {index + 1}/{sorted.length} 页
                </span>
                <button
                  type="button"
                  className="button button-primary"
                  onClick={() => {
                    setActiveWorkspace(workspace.workspaceId);
                    navigate("/map");
                  }}
                >
                  <Map size={17} />
                  进入此观察旅程
                </button>
                <button
                  type="button"
                  className="button button-danger-soft"
                  onClick={() => setDeleteOpen(true)}
                >
                  <Trash2 size={16} />
                  删除观察旅程
                </button>
              </div>
              <button
                type="button"
                className="button button-ghost"
                disabled={index >= sorted.length - 1}
                onClick={() =>
                  setIndex((value) => Math.min(sorted.length - 1, value + 1))
                }
              >
                下一页
                <ArrowRight size={17} />
              </button>
            </footer>
          </>
        ) : (
          <section className="empty-state journal-empty">
            <span className="empty-icon">
              <BookOpen size={28} />
            </span>
            <h2>还没有观察旅程</h2>
            <p>连接一个 AI Agent 的工作文件夹后，重要的处理和已完成观察点会保存在这里。</p>
            <button
              type="button"
              className="button button-primary"
              onClick={() => navigate("/new")}
            >
              连接 AI Agent 工作文件夹
            </button>
          </section>
        )}
      </div>
      <Modal
        open={deleteOpen && Boolean(workspace)}
        size="small"
        eyebrow="Delete observation journey"
        title={`删除“${workspace?.title || "此观察旅程"}”？`}
        description="这会移除此浏览器中保存的观察旅程、观察地图、工作线程、观察线索和巢记记录。"
        onClose={() => {
          if (!deleting) setDeleteOpen(false);
        }}
        footer={
          <>
            <button
              type="button"
              className="button button-ghost"
              disabled={deleting}
              onClick={() => setDeleteOpen(false)}
            >
              取消
            </button>
            <button
              type="button"
              className="button button-danger-soft"
              disabled={deleting}
              onClick={() => void confirmDelete()}
            >
              <Trash2 size={16} />
              {deleting ? "正在删除…" : "确认删除"}
            </button>
          </>
        }
      >
        <div className="workspace-delete-summary">
          <strong>电脑中的项目文件不会被删除</strong>
          <p>
            FlowLens 也不会移除各工作文件夹中的 <code>.flowlens</code> 中间文档，
            之后仍可重新连接。
          </p>
          <span>
            {(workspace?.threads || []).length} 个工作线程 · {workspace?.reports.length || 0} 条观察线索
          </span>
        </div>
      </Modal>
    </AppShell>
  );
}
