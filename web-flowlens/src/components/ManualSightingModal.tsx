import { useMutation } from "@tanstack/react-query";
import { ClipboardPenLine, ShieldCheck } from "lucide-react";
import { useEffect, useState } from "react";
import { ApiRequestError, createManualSighting } from "../lib/api";
import { makeLocalReport, reportFromDto } from "../lib/models";
import {
  selectActiveWorkspace,
  useFlowLensStore,
} from "../store/useFlowLensStore";
import type { ObservationPoint, ReportType } from "../types";
import { Modal } from "./Modal";

const signalTypes: Array<{ value: ReportType; label: string }> = [
  { value: "pending_verification", label: "阶段进展" },
  { value: "candidate_complete", label: "可能完成" },
  { value: "blocked", label: "工作受阻" },
  { value: "drifted", label: "方向变化" },
  { value: "branched", label: "产生新分支" },
];

export function ManualSightingModal({
  node,
  open,
  onClose,
}: {
  node?: ObservationPoint;
  open: boolean;
  onClose: () => void;
}) {
  const workspace = useFlowLensStore(selectActiveWorkspace);
  const applyIncomingReport = useFlowLensStore(
    (state) => state.applyIncomingReport,
  );
  const addNotice = useFlowLensStore((state) => state.addNotice);
  const [summary, setSummary] = useState("");
  const [reportType, setReportType] =
    useState<ReportType>("pending_verification");

  useEffect(() => {
    if (open) {
      setSummary("");
      setReportType("pending_verification");
    }
  }, [open]);

  const mutation = useMutation({
    mutationFn: async () => {
      if (!workspace || !node || !summary.trim()) {
        throw new Error("请先粘贴或写下一段进展摘要。");
      }
      const annotated = `[观察线索类型：${signalTypes.find((item) => item.value === reportType)?.label}]\n${summary.trim()}`;
      return createManualSighting(workspace, node, annotated);
    },
    onSuccess: (dto) => {
      applyIncomingReport(reportFromDto(dto));
      addNotice({
        tone: "success",
        title: "已记录观察线索",
        message: "它不会强制改变地图，你可以在合适的时候决定是否介入。",
      });
      onClose();
    },
    onError: (cause) => {
      if (!workspace || !node) return;
      const canFallback =
        cause instanceof ApiRequestError &&
        (cause.kind === "network" || cause.kind === "timeout");
      if (!canFallback) {
        addNotice({
          tone: "warning",
          title: "观察线索未保存",
          message:
            cause instanceof Error
              ? cause.message
              : "本地服务拒绝了这次请求，请检查内容后重试。",
        });
        return;
      }
      applyIncomingReport(
        makeLocalReport(
          workspace.workspaceId,
          node.nodeId,
          summary.trim(),
          reportType,
        ),
      );
      addNotice({
        tone: "warning",
        title: "已在本地记录观察线索",
        message: "本地服务未连接，但你仍可继续管理观察线索。",
      });
      onClose();
    },
  });

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow="Manual observation clue"
      title="手动添加观察线索"
      description="记录一项值得之后回看的变化。它可以是进展、阻塞、方向变化或一个正在形成的新分支。"
      footer={
        <>
          <button type="button" className="button button-ghost" onClick={onClose}>
            取消
          </button>
          <button
            type="button"
            className="button button-primary"
            disabled={!summary.trim() || mutation.isPending}
            onClick={() => mutation.mutate()}
          >
            <ClipboardPenLine size={17} />
            {mutation.isPending ? "正在记录观察线索…" : "记录观察线索"}
          </button>
        </>
      }
    >
      <div className="manual-form">
        <div>
          <p className="field-label">这是什么类型的观察线索？</p>
          <div className="segmented-wrap">
            {signalTypes.map((item) => (
              <button
                key={item.value}
                type="button"
                className={reportType === item.value ? "active" : ""}
                onClick={() => setReportType(item.value)}
              >
                {item.label}
              </button>
            ))}
          </div>
        </div>
        <label className="field">
          <span className="field-label">进展摘要</span>
          <textarea
            rows={8}
            maxLength={1200}
            value={summary}
            onChange={(event) => setSummary(event.target.value)}
            placeholder="粘贴 AI Agent 总结、阶段性结果或你的工作备注。最好包含产出了什么，以及为什么值得现在检查。"
          />
          <small>{summary.length}/1200</small>
        </label>
        <div className="quiet-info">
          <ShieldCheck size={19} />
          <span>
            <strong>这不是验收请求</strong>
            它只是把值得回看的变化留在观察事件列表中。
          </span>
        </div>
      </div>
    </Modal>
  );
}
