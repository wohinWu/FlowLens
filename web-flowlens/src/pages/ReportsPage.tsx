import {
  ArrowRight,
  BellRing,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock3,
  Eye,
  MapPin,
  PauseCircle,
  X,
} from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { Navigate, useNavigate } from "react-router-dom";
import { AgentBadge } from "../components/AgentBadge";
import { AppShell } from "../components/AppShell";
import { ConceptTerm } from "../components/ConceptTerm";
import { StatusBadge } from "../components/StatusBadge";
import { formatDateTime } from "../lib/format";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import type { ReportType, UserDecision } from "../types";

const typeCopy: Record<ReportType, { label: string; hint: string }> = {
  candidate_complete: {
    label: "可能完成",
    hint: "这个观察点可能已经完成。你可以标记为已完成，也可以继续观察。",
  },
  pending_verification: {
    label: "阶段进展",
    hint: "出现了一项值得看一眼的阶段变化，但它不要求你进行正式验收。",
  },
  blocked: {
    label: "工作受阻",
    hint: "AI Agent 可能正在等待输入、权限或外部条件；现在介入可能有帮助。",
  },
  drifted: {
    label: "方向变化",
    hint: "当前工作与原先理解出现明显差异，值得决定是否更新观察地图。",
  },
  branched: {
    label: "发现新分支",
    hint: "协作中出现了一个可能需要单独跟踪的新方向。",
  },
};

export function ReportsPage() {
  const navigate = useNavigate();
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const resolveReport = useFlowLensStore((state) => state.resolveReport);
  const [index, setIndex] = useState(0);

  const queue = useMemo(
    () =>
      [...(workspace?.reports || [])]
        .filter(
          (report) =>
            report.reportStatus === "pending" || report.reportStatus === "stale",
        )
        .sort((a, b) => b.createdAt - a.createdAt),
    [workspace],
  );
  const report = queue[index];
  const node = workspace?.nodes.find((item) => item.nodeId === report?.nodeId);

  useEffect(() => {
    if (!queue.length) setIndex(0);
    else if (index > queue.length - 1) setIndex(queue.length - 1);
  }, [index, queue.length]);

  if (!workspace) return <Navigate to="/" replace />;

  const decide = (decision: UserDecision) => {
    if (!report) return;
    resolveReport(report.reportId, decision);
  };

  return (
    <AppShell>
      <div className="reports-page">
        <header className="page-heading reports-heading">
          <div>
            <p className="eyebrow">Observation events</p>
            <h1><ConceptTerm concept="observationEvents">观察事件</ConceptTerm></h1>
            <p>这里不是验收队列。只有可能值得你查看的重要变化才会出现。</p>
          </div>
          {queue.length ? (
            <div className="report-counter">
              <span>{queue.length} 条待查看</span>
              <strong>{index + 1} / {queue.length}</strong>
            </div>
          ) : null}
        </header>

        {report && node ? (
          <div className="report-stage">
            <aside className="report-rail">
              <span className="report-rail-line" />
              {queue.map((item, itemIndex) => (
                <button
                  key={item.reportId}
                  type="button"
                  className={itemIndex === index ? "active" : ""}
                  onClick={() => setIndex(itemIndex)}
                  aria-label={`查看第 ${itemIndex + 1} 条观察线索`}
                >
                  <span>{itemIndex + 1}</span>
                  <small>{formatDateTime(item.createdAt)}</small>
                </button>
              ))}
            </aside>
            <article className="report-card attention-event-card">
              <header className="report-card-header">
                <div className="report-kind">
                  <span className="candidate-dot" />
                  <span>
                    <small><ConceptTerm concept="observationClue">Observation clue</ConceptTerm></small>
                    <strong>
                      {report.reportType === "candidate_complete" ? (
                        <ConceptTerm concept="possibleComplete">
                          {typeCopy[report.reportType].label}
                        </ConceptTerm>
                      ) : typeCopy[report.reportType].label}
                    </strong>
                  </span>
                </div>
                <span className="report-time">{formatDateTime(report.createdAt)}</span>
              </header>
              <div className="report-node-row">
                <MapPin size={17} />
                <span>{node.title}</span>
                <AgentBadge name={node.toolName || workspace.primaryAgent} />
              </div>
              <h2>{report.title}</h2>
              <p className="report-hint">{typeCopy[report.reportType].hint}</p>

              <section className="report-content-block">
                <span className="mini-label">发生了什么</span>
                <p>{report.summary}</p>
              </section>
              <section className="evidence-card">
                <div className="evidence-heading">
                  <span><Eye size={17} />可回看的上下文</span>
                  <strong>
                    {Math.round((report.evidence?.confidence || 0) * 100)}%
                    <small> 可信度</small>
                  </strong>
                </div>
                <blockquote>
                  “{report.evidence?.quote || "AI Agent 没有留下更具体的上下文片段。"}”
                </blockquote>
                <div className="evidence-meta">
                  <span>来源：{report.evidence?.sourceLabel || node.toolName || "手动记录"}</span>
                  <span>触发：{report.evidence?.rule || "attention_signal"}</span>
                </div>
              </section>
              <div className="report-current-status">
                <span>观察点的建议状态</span>
                <StatusBadge status={report.possibleStatus} />
              </div>

              <div className="report-actions attention-actions">
                <button
                  type="button"
                  className="button button-primary"
                  onClick={() => decide("confirmed")}
                >
                  <CheckCircle2 size={17} />
                  {report.reportType === "candidate_complete"
                    ? <ConceptTerm concept="completed" focusable={false}>标记观察点已完成</ConceptTerm>
                    : "我已处理这条线索"}
                </button>
                <button
                  type="button"
                  className="button button-secondary"
                  onClick={() => decide("marked_pending")}
                >
                  <Clock3 size={17} />
                  <ConceptTerm concept="laterReminder" focusable={false}>
                    稍后再提醒
                  </ConceptTerm>
                </button>
                <button
                  type="button"
                  className="button button-secondary"
                  onClick={() => decide("ignored")}
                >
                  <X size={17} />
                  忽略这条线索
                </button>
                <button
                  type="button"
                  className="text-action"
                  onClick={() => decide("stopped_observing")}
                >
                  <PauseCircle size={16} />
                  停止观察此观察点
                </button>
              </div>
              <button
                type="button"
                className="view-node-link"
                onClick={() => navigate(`/map?node=${node.nodeId}`)}
              >
                回到观察地图查看上下文
                <ArrowRight size={16} />
              </button>
            </article>
            <aside className="report-bird-note" aria-hidden="true">
              <img src="/assets/report-bird.png" alt="" />
              <span>值得看一眼</span>
            </aside>
          </div>
        ) : (
          <section className="empty-state reports-empty">
            <span className="empty-icon"><BellRing size={28} /></span>
            <h2>现在没有事情需要你介入</h2>
            <p>保持在自己的节奏里。出现等待、阻塞或重要变化时，FlowLens 会生成观察线索。</p>
            <div>
              <button
                type="button"
                className="button button-primary"
                onClick={() => navigate("/map")}
              >
                返回观察地图
              </button>
              <button
                type="button"
                className="button button-secondary"
                onClick={() => navigate("/journal")}
              >
                查看巢记
              </button>
            </div>
          </section>
        )}

        {queue.length > 1 ? (
          <footer className="report-pager">
            <button
              type="button"
              className="button button-ghost"
              disabled={index === 0}
              onClick={() => setIndex((value) => Math.max(0, value - 1))}
            >
              <ChevronLeft size={17} />上一条
            </button>
            <span>可以现在介入，也可以留到更合适的注意力间隙。</span>
            <button
              type="button"
              className="button button-ghost"
              disabled={index >= queue.length - 1}
              onClick={() => setIndex((value) => Math.min(queue.length - 1, value + 1))}
            >
              下一条<ChevronRight size={17} />
            </button>
          </footer>
        ) : null}
      </div>
    </AppShell>
  );
}
