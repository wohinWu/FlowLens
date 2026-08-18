import {
  BookOpen,
  Bot,
  Map,
  RadioTower,
  ScrollText,
  Telescope,
} from "lucide-react";
import type { PropsWithChildren, ReactNode } from "react";
import { NavLink } from "react-router-dom";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import { ConceptTerm } from "./ConceptTerm";

export function Brand({ compact = false }: { compact?: boolean }) {
  return (
    <NavLink to="/" className={`brand ${compact ? "brand-compact" : ""}`}>
      <span className="brand-mark" aria-hidden="true">
        <span className="brand-lens brand-lens-a" />
        <span className="brand-lens brand-lens-b" />
      </span>
      <span className="brand-copy">
        <strong>FlowLens</strong>
        {!compact ? <small>栖点</small> : null}
      </span>
    </NavLink>
  );
}

export function AppShell({
  children,
  actions,
}: PropsWithChildren<{ actions?: ReactNode }>) {
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const backendStatus = useFlowLensStore((state) => state.backendStatus);
  const pending = workspace?.reports.filter(
    (report) =>
      report.reportStatus === "pending" || report.reportStatus === "stale",
  ).length;
  const observable = workspace?.nodes.find(
    (node) => node.isLeaf && node.assigneeType !== "unassigned",
  );

  return (
    <div className="app-shell">
      <header className="topbar">
        <Brand />
        <nav className="main-nav" aria-label="主要导航">
          <NavLink to="/map">
            <Map size={17} />
            <ConceptTerm concept="observationMap" focusable={false}>
              观察地图
            </ConceptTerm>
          </NavLink>
          <NavLink to="/threads">
            <Bot size={17} />
            <ConceptTerm concept="workThread" focusable={false}>
              工作线程
            </ConceptTerm>
          </NavLink>
          <NavLink to="/reports">
            <ScrollText size={17} />
            <ConceptTerm concept="observationEvents" focusable={false}>
              观察事件
            </ConceptTerm>
            {pending ? <span className="nav-badge">{pending}</span> : null}
          </NavLink>
          <NavLink
            to={observable ? `/telescope/${observable.nodeId}` : "/map"}
          >
            <Telescope size={17} />
            <ConceptTerm concept="telescope" focusable={false}>
              望远镜
            </ConceptTerm>
          </NavLink>
          <NavLink to="/journal">
            <BookOpen size={17} />
            <ConceptTerm concept="nestJournal" focusable={false}>
              巢记
            </ConceptTerm>
          </NavLink>
        </nav>
        <div className="topbar-actions">
          <span className={`connection-state connection-${backendStatus}`}>
            <RadioTower size={14} />
            <ConceptTerm concept="connectionState">
              {backendStatus === "online"
                ? "本地服务已连接"
                : backendStatus === "connecting"
                  ? "正在连接本地服务"
                  : "离线演示"}
            </ConceptTerm>
          </span>
          {actions}
        </div>
      </header>
      <main className="app-main">{children}</main>
    </div>
  );
}
