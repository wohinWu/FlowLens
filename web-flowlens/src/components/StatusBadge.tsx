import { CircleCheck, CircleDashed, Eye, ShieldQuestion, TriangleAlert } from "lucide-react";
import { statusLabel } from "../lib/labels";
import type { PointStatus } from "../types";

const iconByStatus = {
  not_started: CircleDashed,
  in_progress: Eye,
  candidate_complete: ShieldQuestion,
  pending_verification: ShieldQuestion,
  blocked: TriangleAlert,
  drifted: TriangleAlert,
  branched: TriangleAlert,
  verified_complete: CircleCheck,
  ignored: CircleDashed,
};

export function StatusBadge({ status }: { status: PointStatus }) {
  const Icon = iconByStatus[status];
  return (
    <span className={`status-badge status-${status}`}>
      <Icon size={13} aria-hidden="true" />
      {statusLabel[status]}
    </span>
  );
}
