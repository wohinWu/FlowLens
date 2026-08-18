import type { PointStatus } from "../types";

export const statusLabel: Record<PointStatus, string> = {
  not_started: "尚未开始",
  in_progress: "正在推进",
  candidate_complete: "可能完成",
  pending_verification: "有线索待查看",
  blocked: "受阻",
  drifted: "方向变化",
  branched: "新分支",
  verified_complete: "已完成",
  ignored: "已停止观察",
};
