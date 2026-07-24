"""在目标项目文件夹生成 FlowLens 的 .flowlens 协议文件与 SKILL.md。

协议草案（详见重构校验清单第 12/13 条）：
- .flowlens/state.json      coding agent 写入的当前进展快照（含可选 report 块）
- .flowlens/events.jsonl    逐行事件流（每行一个 JSON）
- .flowlens/session_summary.md  人类可读摘要
- SKILL.md                  给 coding agent 的轻量说明，告诉它如何记录进展信号
"""

from __future__ import annotations

import json
from datetime import datetime, timezone
from pathlib import Path
from typing import Any


def _now_ts() -> int:
    return int(datetime.now(timezone.utc).timestamp())


def _initial_state(workspace_id: str, node_id: str, node_title: str) -> dict[str, Any]:
    return {
        "workspace_id": workspace_id,
        "node_id": node_id,
        "title": node_title,
        # 节点状态：in_progress / candidate_complete / blocked / drifted / branched
        "status": "in_progress",
        "summary": "",
        "updated_at": _now_ts(),
        # 可选：当 agent 认为达到里程碑时填写，watcher 会据此生成候选报告
        "report": None,
    }


SKILL_TEMPLATE = """# FlowLens Skill

FlowLens 正在观察这个项目文件夹，用来把你的工作进展外化成「观鸟报告」。
它不会替你点亮地图——所有报告仍需用户在 FlowLens 中确认。

## 你的职责

当你在本项目中推进与下面这个观察点相关的工作时，请更新 `.flowlens/` 下的状态文件，
让 FlowLens 能发现进展线索（鸟影）。

- 观察点标题：{node_title}
- 观察点说明：{node_description}
- workspace_id：{workspace_id}
- node_id：{node_id}

## 如何记录进展

1. 每当有有意义的进展（完成一个子步骤、产出可验收结果、遇到阻塞、目标发生偏移），
   向 `.flowlens/events.jsonl` 追加一行 JSON：

   ```json
   {{"ts": 1700000000, "role": "assistant", "text": "已完成 X，产出 Y"}}
   ```

2. 同步更新 `.flowlens/state.json` 的 `status` 与 `summary` 字段。
   `status` 允许值：`in_progress` / `candidate_complete` / `blocked` / `drifted` / `branched`。

3. 当你判断该观察点「可能已完成 / 阻塞 / 偏移 / 产生新分支」时，
   在 `.flowlens/state.json` 写入 `report` 块（这会触发一条候选报告）：

   ```json
   "report": {{
     "report_type": "candidate_complete",
     "title": "观察到该节点可能已完成",
     "summary": "简述你做了什么、为什么认为达到里程碑",
     "evidence": {{"quote": "关键产出原文片段", "rule": "milestone_reached", "confidence": 0.8}},
     "suggested_actions": ["确认完成", "标记待验证", "继续观察"]
   }}
   ```

   写入后请同时刷新 `updated_at`（Unix 秒），FlowLens 通过它检测变化。

## 重要原则

- 你只生成「候选判断」，不要假设用户已确认。
- 不要写入与本观察点无关的隐私内容。
- 报告证据要可追溯（引用真实产出片段）。
"""


def generate_skill_files(
    folder_path: str,
    workspace_id: str,
    node_id: str,
    node_title: str,
    node_description: str,
) -> dict[str, Any]:
    base = Path(folder_path).expanduser()
    base.mkdir(parents=True, exist_ok=True)

    flowlens_dir = base / ".flowlens"
    flowlens_dir.mkdir(parents=True, exist_ok=True)

    state_path = flowlens_dir / "state.json"
    events_path = flowlens_dir / "events.jsonl"
    summary_path = flowlens_dir / "session_summary.md"
    skill_path = base / "SKILL.md"

    created: list[str] = []

    # state.json：仅在不存在时初始化，避免覆盖 agent 已写入的进展
    if not state_path.exists():
        state_path.write_text(
            json.dumps(_initial_state(workspace_id, node_id, node_title), ensure_ascii=False, indent=2),
            encoding="utf-8",
        )
        created.append(str(state_path))

    if not events_path.exists():
        events_path.write_text("", encoding="utf-8")
        created.append(str(events_path))

    if not summary_path.exists():
        summary_path.write_text(
            f"# FlowLens Session Summary\n\n- 观察点：{node_title}\n- node_id：{node_id}\n\n（由 coding agent 持续更新）\n",
            encoding="utf-8",
        )
        created.append(str(summary_path))

    # SKILL.md：总是刷新为最新（绑定的节点信息可能变化）
    skill_path.write_text(
        SKILL_TEMPLATE.format(
            node_title=node_title or "(未命名观察点)",
            node_description=node_description or "(无说明)",
            workspace_id=workspace_id,
            node_id=node_id,
        ),
        encoding="utf-8",
    )
    created.append(str(skill_path))

    return {
        "status": "ok",
        "folder_path": str(base),
        "flowlens_dir": str(flowlens_dir),
        "created_or_updated": created,
    }
