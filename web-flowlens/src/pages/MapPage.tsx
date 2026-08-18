import {
  Bot,
  ChevronRight,
  Eye,
  FolderLock,
  Link2,
  Plus,
  ScrollText,
  ShieldCheck,
} from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { Navigate, useNavigate, useSearchParams } from "react-router-dom";
import { AgentBadge } from "../components/AgentBadge";
import { AppShell } from "../components/AppShell";
import { ConceptTerm } from "../components/ConceptTerm";
import { HexMap } from "../components/HexMap";
import { ManualSightingModal } from "../components/ManualSightingModal";
import { PointDetailDrawer } from "../components/PointDetailDrawer";
import { StatusBadge } from "../components/StatusBadge";
import { CODING_AGENTS } from "../lib/agents";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";

export function MapPage() {
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const addChildNode = useFlowLensStore((state) => state.addChildNode);
  const backendStatus = useFlowLensStore((state) => state.backendStatus);
  const [selectedNodeId, setSelectedNodeId] = useState<string | undefined>(
    searchParams.get("node") || undefined,
  );
  const [manualOpen, setManualOpen] = useState(false);

  useEffect(() => {
    const nodeFromUrl = searchParams.get("node");
    if (nodeFromUrl) setSelectedNodeId(nodeFromUrl);
  }, [searchParams]);

  const leafNodes = useMemo(
    () => workspace?.nodes.filter((node) => node.isLeaf) || [],
    [workspace],
  );
  const selected = workspace?.nodes.find(
    (node) => node.nodeId === selectedNodeId,
  );
  const pendingReports =
    workspace?.reports.filter(
      (report) =>
        report.reportStatus === "pending" || report.reportStatus === "stale",
    ).length || 0;
  const activeCount = leafNodes.filter(
    (node) => node.status === "in_progress",
  ).length;
  const settled = leafNodes.filter((node) =>
    ["verified_complete", "ignored"].includes(node.status),
  ).length;
  const workThreads = (workspace?.threads || []).filter(
    (thread) => thread.status !== "archived",
  );
  const readyThreadCount = workThreads.filter(
    (thread) => thread.protocolReady && thread.status !== "error",
  ).length;
  const unassignedNodes = leafNodes.filter(
    (node) => !node.threadIds?.length && node.assigneeType === "unassigned",
  );

  if (!workspace) return <Navigate to="/" replace />;

  return (
    <AppShell
      actions={
        <button
          type="button"
          className="button button-primary button-small"
          onClick={() => {
            const id = addChildNode(workspace.rootNodeId);
            setSelectedNodeId(id);
          }}
        >
          <Plus size={16} />
          添加观察点
        </button>
      }
    >
      <div className="map-page">
        <header className="page-heading map-page-heading">
          <div>
            <p className="eyebrow">Living observation map</p>
            <h1><ConceptTerm concept="observationMap">观察地图</ConceptTerm></h1>
            <p>{workspace.title} · 观察地图会随你和 AI Agent 的协作继续变化</p>
          </div>
          <div className="map-progress">
            <span>
              <strong>{activeCount}</strong> 个观察点正在推进 · {pendingReports} 条观察线索待查看
            </span>
            <div className="progress-track">
              <span
                style={{
                  width: `${workThreads.length ? Math.round((readyThreadCount / workThreads.length) * 100) : 0}%`,
                }}
              />
            </div>
          </div>
        </header>
        {unassignedNodes.length ? (
          <section className="map-assignment-guide">
            <span className="map-assignment-guide-icon"><Link2 size={21} /></span>
            <div>
              <strong>地图已经建立，还需要把观察点分配给具体 AI 对话</strong>
              <p>观察点说明“接下来关注什么”，工作线程说明“在哪一段 AI 对话中推进”。未分配的观察点不会产生可归属的观察事件。</p>
              <small>当前有 {unassignedNodes.length} 个观察点尚未分配。分配后请把自动复制的同步指令发送到原 AI 对话。</small>
            </div>
            <button type="button" className="button button-primary button-small" onClick={() => {
              const nodeId = unassignedNodes[0]?.nodeId;
              if (!nodeId) return;
              setSelectedNodeId(nodeId);
              setSearchParams({ node: nodeId }, { replace: true });
            }}>分配第一个观察点<ChevronRight size={15} /></button>
          </section>
        ) : null}
        <div className="map-layout">
          <HexMap
            workspace={workspace}
            selectedNodeId={selectedNodeId}
            onSelect={(nodeId) => {
              setSelectedNodeId(nodeId);
              setSearchParams({ node: nodeId }, { replace: true });
            }}
          />
          <aside className="map-sidebar">
            <section className="side-card signal-summary-card">
              <div className="side-card-header">
                <div>
                  <span className="mini-label">Observation clues</span>
                  <h2>观察概览</h2>
                </div>
                <span
                  className={`live-indicator ${
                    workspace.isDemo ? "status-demo" : `status-${backendStatus}`
                  }`}
                >
                  <span />
                  {workspace.isDemo
                    ? "演示数据（不连接本地服务）"
                    : backendStatus === "online"
                    ? "本地服务已连接"
                    : backendStatus === "connecting"
                      ? "正在连接本地服务"
                      : "本地服务已离线"}
                </span>
              </div>
              <button
                type="button"
                className="report-callout"
                onClick={() => navigate("/reports")}
              >
                <span className="report-callout-icon">
                  <ScrollText size={20} />
                </span>
                <span>
                  <small>只在值得介入时出现</small>
                  <strong>{pendingReports} 条观察线索</strong>
                </span>
                <ChevronRight size={18} />
              </button>
              <div className="summary-metrics">
                <div>
                  <Eye size={17} />
                  <span>
                    <strong>
                      {
                        leafNodes.filter(
                          (node) => node.status === "in_progress",
                        ).length
                      }
                    </strong>
                    正在推进
                  </span>
                </div>
                <div>
                  <ShieldCheck size={17} />
                  <span>
                    <strong>{settled}</strong>
                    已结束观察
                  </span>
                </div>
              </div>
            </section>

            <section className="side-card">
              <div className="side-card-header">
                <div>
                  <span className="mini-label">Work threads</span>
                  <h2><ConceptTerm concept="workThread">工作线程状态</ConceptTerm></h2>
                </div>
                <Bot size={19} />
              </div>
              <div className="agent-overview-list">
                {workThreads.map((thread) => (
                  <div className="workspace-folder-summary" key={thread.threadId}>
                    <FolderLock size={18} />
                    <span>
                      <strong>{thread.title}</strong>
                      <small title={thread.folderPath}>{thread.folderPath}</small>
                    </span>
                    <span className={thread.protocolReady && thread.status !== "error" ? "dot-online" : "dot-waiting"} />
                  </div>
                ))}
                {CODING_AGENTS.map((agent) => {
                  const assigned = leafNodes.filter(
                    (node) => node.toolName === agent,
                  );
                  const active = assigned.filter(
                    (node) => node.status === "in_progress",
                  ).length;
                  const agentThreads = workThreads.filter(
                    (thread) => thread.agent === agent,
                  ).length;
                  return (
                    <div key={agent}>
                      <AgentBadge name={agent} compact />
                      <span>
                        <strong>{agent}</strong>
                        <small>
                          {assigned.length || agentThreads
                            ? `${agentThreads} 个工作线程 · ${assigned.length} 个观察点 · ${active} 个正在推进`
                            : "尚未分配工作线程"}
                        </small>
                      </span>
                      <span
                        className={assigned.length || agentThreads ? "dot-online" : "dot-muted"}
                      />
                    </div>
                  );
                })}
              </div>
            </section>

            <section className="side-card current-point-card">
              <div className="side-card-header">
                <div>
                  <span className="mini-label">Current observation point</span>
                  <h2><ConceptTerm concept="observationPoint">当前观察点</ConceptTerm></h2>
                </div>
                {selected ? <StatusBadge status={selected.status} /> : null}
              </div>
              {selected ? (
                <>
                  <strong className="current-point-title">{selected.title}</strong>
                   <p>{selected.description || "这个观察点仍在形成。"}</p>
                  <button
                    type="button"
                    className="button button-secondary button-wide"
                    onClick={() => {
                      setSelectedNodeId(selected.nodeId);
                      setSearchParams({ node: selected.nodeId }, { replace: true });
                    }}
                  >
                    查看详情
                    <ChevronRight size={17} />
                  </button>
                  {selected.isLeaf ? (
                    <button
                      type="button"
                      className="text-action centered"
                      onClick={() => setManualOpen(true)}
                    >
                      <Plus size={15} />
                      手动添加观察线索
                    </button>
                  ) : null}
                </>
              ) : (
                <p>选择一个观察点后，可在这里查看摘要并打开详情。</p>
              )}
            </section>
          </aside>
        </div>
        <footer className="map-footer-note">
          <span className="bird-shadow">◒</span>
          列表连接智能助手正在进行的真实工作，图上的条目整理你想关注的事项；每项内容可以指定一个负责人，也可以随时修改，并不是预先锁定的任务计划。
        </footer>
      </div>
      <PointDetailDrawer
        nodeId={selectedNodeId}
        onClose={() => {
          setSelectedNodeId(undefined);
          setSearchParams({}, { replace: true });
        }}
      />
      <ManualSightingModal
        node={selected}
        open={manualOpen}
        onClose={() => setManualOpen(false)}
      />
    </AppShell>
  );
}
