import type {
  Evidence,
  ObservationReport,
  ReportDto,
  ReportType,
} from "../types";

export const unixNow = () => Math.floor(Date.now() / 1000);

export const makeId = (prefix: string) => {
  const random =
    typeof crypto !== "undefined" && "randomUUID" in crypto
      ? crypto.randomUUID().replaceAll("-", "").slice(0, 12)
      : Math.random().toString(36).slice(2, 14);
  return `${prefix}_${random}`;
};

export function reportFromDto(dto: ReportDto): ObservationReport {
  const evidence: Evidence | undefined = dto.evidence
    ? {
        sourceLabel: dto.evidence.source_label || "",
        quote: dto.evidence.quote || "",
        rule: dto.evidence.rule || "",
        confidence: dto.evidence.confidence || 0,
      }
    : undefined;
  return {
    reportId: dto.report_id,
    workspaceId: dto.workspace_id,
    nodeId: dto.node_id,
    threadId: dto.thread_id,
    reportType: dto.report_type || "candidate_complete",
    title: dto.title || "发现新的观察线索",
    summary: dto.summary || "",
    possibleStatus: dto.possible_status || "candidate_complete",
    evidence,
    suggestedActions: dto.suggested_actions || [],
    reportStatus: "pending",
    userDecision: "none",
    createdAt: dto.created_at || unixNow(),
  };
}

export function makeLocalReport(
  workspaceId: string,
  nodeId: string,
  summary: string,
  reportType: ReportType = "pending_verification",
): ObservationReport {
  const title: Record<ReportType, string> = {
    candidate_complete: "这个观察点可能已经完成",
    blocked: "这个观察点可能需要帮助才能继续",
    drifted: "这个观察点的工作方向出现了变化",
    branched: "这个观察点出现了新的工作分支",
    pending_verification: "这个观察点有新的进展值得查看",
  };
  return {
    reportId: makeId("rep_local"),
    workspaceId,
    nodeId,
    reportType,
    title: title[reportType],
    summary,
    possibleStatus: reportType,
    evidence: {
      sourceLabel: "手动记录",
      quote: summary.slice(0, 140),
      rule: "manual_sighting",
      confidence: 0.5,
    },
    suggestedActions: ["现在查看", "稍后提醒", "忽略这条线索"],
    reportStatus: "pending",
    userDecision: "none",
    createdAt: unixNow(),
  };
}
