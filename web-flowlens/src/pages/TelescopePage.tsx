import {
  Bell,
  ChevronLeft,
  Eye,
  Map,
  Pause,
  Play,
  ScrollText,
} from "lucide-react";
import { useEffect, useMemo, useRef, useState } from "react";
import { Navigate, useNavigate, useParams } from "react-router-dom";
import { AppShell } from "../components/AppShell";
import { AgentBadge } from "../components/AgentBadge";
import { ConceptTerm } from "../components/ConceptTerm";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";

type BirdState = "quiet" | "shadow" | "sighted";

const stateText: Record<BirdState, { title: string; description: string }> = {
  quiet: {
    title: "这里还很安静",
    description:
      "继续保持自己的节奏。只有值得你查看的重要变化才会显示鸟影。",
  },
  shadow: {
    title: "有鸟影出现",
    description: "FlowLens 发现了一些变化，但现在还不需要你介入。",
  },
  sighted: {
    title: "发现一只鸟",
    description: "这里可能值得看一眼；你可以现在介入，也可以稍后处理。",
  },
};

export function TelescopePage() {
  const navigate = useNavigate();
  const { nodeId } = useParams();
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const backendStatus = useFlowLensStore((state) => state.backendStatus);
  const [paused, setPaused] = useState(false);
  const node = workspace?.nodes.find((item) => item.nodeId === nodeId);
  const nodeThread = workspace?.threads?.find((thread) =>
    node?.threadIds?.includes(thread.threadId),
  );
  const reports = workspace?.reports.filter(
    (report) => report.nodeId === nodeId,
  );
  const pending = reports?.some(
    (report) =>
      report.reportStatus === "pending" || report.reportStatus === "stale",
  );

  const liveState = useMemo<BirdState>(() => {
    if (!node) return "quiet";
    if (
      pending ||
      node.status === "candidate_complete" ||
      node.status === "pending_verification"
    ) {
      return "sighted";
    }
    if (
      reports?.length ||
      ["blocked", "drifted", "branched"].includes(node.status)
    ) {
      return "shadow";
    }
    return "quiet";
  }, [node, pending, reports?.length]);
  const frozenState = useRef<BirdState>(liveState);
  useEffect(() => {
    if (!paused) frozenState.current = liveState;
  }, [liveState, paused]);
  const birdState = paused ? frozenState.current : liveState;

  const activeOtherNodes =
    workspace?.nodes.filter((item) => {
      if (item.nodeId === nodeId) return false;
      return workspace.reports.some(
        (report) =>
          report.nodeId === item.nodeId &&
          (report.reportStatus === "pending" ||
            report.reportStatus === "stale"),
      );
    }) || [];

  if (!workspace) return <Navigate to="/" replace />;
  if (!node) return <Navigate to="/map" replace />;

  return (
    <AppShell>
      <div className="telescope-page">
        <header className="telescope-heading">
          <button
            type="button"
            className="button button-ghost"
            onClick={() => navigate(`/map?node=${node.nodeId}`)}
          >
            <ChevronLeft size={17} />
            返回地图
          </button>
          <div>
            <p className="eyebrow">Telescope view</p>
            <h1><ConceptTerm concept="telescope">望远镜视角</ConceptTerm></h1>
          </div>
          <button
            type="button"
            className="button button-secondary"
            onClick={() => setPaused((value) => !value)}
          >
            {paused ? <Play size={17} /> : <Pause size={17} />}
            <ConceptTerm concept="pauseScope" focusable={false}>
              {paused ? "继续画面刷新" : "暂停画面刷新"}
            </ConceptTerm>
          </button>
        </header>
        <div className="telescope-layout">
          <section className="lens-column">
            <div className={`telescope-lens lens-${birdState}`}>
              <div className="lens-sky" />
              <div className="lens-cloud lens-cloud-a" />
              <div className="lens-cloud lens-cloud-b" />
              <div className="lens-hill lens-hill-a" />
              <div className="lens-hill lens-hill-b" />
              <div className="lens-water" />
              <div className="lens-bird-wrap">
                <img src="/assets/bird.png" className="lens-bird" alt="" />
              </div>
              <div className="reeds reeds-left">
                <i />
                <i />
                <i />
                <i />
              </div>
              <div className="reeds reeds-right">
                <i />
                <i />
                <i />
                <i />
                <i />
              </div>
              <div className="lens-vignette" />
              {paused ? <span className="paused-badge">画面刷新已暂停</span> : null}
            </div>
            <div className={`bird-state-copy state-${birdState}`}>
              <span className="state-icon">
                {birdState === "sighted" ? (
                  <Bell size={21} />
                ) : (
                  <Eye size={21} />
                )}
              </span>
              <div>
                <h2>{stateText[birdState].title}</h2>
                <p>{stateText[birdState].description}</p>
              </div>
            </div>
          </section>
          <aside className="telescope-panel">
            <span className="mini-label"><ConceptTerm concept="observationPoint">当前观察点</ConceptTerm></span>
            <h2>{node.title}</h2>
            <p>{node.description}</p>
            <div className="telescope-agent-row">
              <AgentBadge name={nodeThread?.agent || node.toolName} />
              <span
                className={
                  paused || backendStatus !== "online"
                    ? "dot-waiting"
                    : "dot-online"
                }
              />
              <small>
                {paused
                  ? "画面刷新已暂停"
                  : backendStatus === "online"
                    ? "正在读取工作线程更新"
                    : backendStatus === "connecting"
                      ? "正在连接本地服务"
                      : "本地服务已离线"}
              </small>
            </div>
            <div className="telescope-signal-card">
              <span>
                <strong>{reports?.length || 0}</strong>
                历史观察线索
              </span>
              <span>
                <strong>{pending ? 1 : 0}</strong>
                待处理观察线索
              </span>
            </div>
            <button
              type="button"
              className="button button-primary button-wide"
              disabled={!pending}
              onClick={() => navigate("/reports")}
            >
              <ScrollText size={17} />
              {pending ? "查看观察事件" : "暂时无需介入"}
            </button>
            <button
              type="button"
              className="button button-secondary button-wide"
              onClick={() => navigate(`/map?node=${node.nodeId}`)}
            >
              <Map size={17} />
              返回观察地图
            </button>

            {activeOtherNodes.length ? (
              <div className="peripheral-signals">
                <span className="field-label">其他观察点也有动静</span>
                {activeOtherNodes.map((other) => (
                  <button
                    type="button"
                    key={other.nodeId}
                    onClick={() => navigate(`/telescope/${other.nodeId}`)}
                  >
                    <span className="signal-pulse" />
                    <span>
                      <strong>{other.title}</strong>
                      <small>点击切换观察</small>
                    </span>
                  </button>
                ))}
              </div>
            ) : null}
          </aside>
        </div>
      </div>
    </AppShell>
  );
}
