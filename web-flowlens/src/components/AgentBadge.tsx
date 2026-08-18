import { CODING_AGENTS } from "../lib/agents";
import type { CodingAgent } from "../types";

const shortName: Record<CodingAgent, string> = {
  Cursor: "Cu",
  "OpenAI Codex": "Cx",
  "Claude Code": "Cl",
};

export function AgentBadge({
  name,
  compact = false,
}: {
  name?: string;
  compact?: boolean;
}) {
  const known = CODING_AGENTS.find(
    (agent) => agent === name,
  );
  if (!known) {
    return (
      <span className={`agent-badge agent-manual ${compact ? "compact" : ""}`}>
        <span>你</span>
        {!compact ? "手动记录" : null}
      </span>
    );
  }
  return (
    <span
      className={`agent-badge agent-${known.toLowerCase().replaceAll(" ", "-")} ${
        compact ? "compact" : ""
      }`}
    >
      <span>{shortName[known]}</span>
      {!compact ? known : null}
    </span>
  );
}
