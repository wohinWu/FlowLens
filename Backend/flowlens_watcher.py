"""FlowLens 项目文件夹监听器。

为每个登记的观察点（node_id）轮询其绑定项目文件夹下的 `.flowlens/state.json`，
当内容发生变化时，将其翻译成「观鸟报告」并通过 WebSocket 推送给 FlowLens。

设计原则（对应需求文档 §6.7 状态识别原则）：
- 只生成候选判断，关键状态由用户确认。
- 不主动读取与本观察点无关的隐私内容（仅读 .flowlens/state.json）。
"""

from __future__ import annotations

import asyncio
import json
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Awaitable, Callable
from uuid import uuid4

MessagePusher = Callable[[dict[str, Any]], Awaitable[None]]


def _now_ts() -> int:
    return int(datetime.now(timezone.utc).timestamp())


_STATUS_TO_REPORT_TYPE = {
    "candidate_complete": "candidate_complete",
    "blocked": "blocked",
    "drifted": "drifted",
    "branched": "branched",
    "pending_verification": "pending_verification",
}


class _WatchEntry:
    def __init__(self, workspace_id: str, node_id: str, node_title: str, folder_path: str, poll_interval: float):
        self.workspace_id = workspace_id
        self.node_id = node_id
        self.node_title = node_title
        self.folder_path = folder_path
        self.poll_interval = max(1.0, poll_interval)
        self.last_signature: str | None = None
        self.task: asyncio.Task | None = None


class FlowLensWatcher:
    def __init__(self, push_message: MessagePusher) -> None:
        self._push_message = push_message
        self._entries: dict[str, _WatchEntry] = {}
        self._lock = asyncio.Lock()

    def _key(self, workspace_id: str, node_id: str) -> str:
        return f"{workspace_id}::{node_id}"

    async def register(
        self,
        workspace_id: str,
        node_id: str,
        node_title: str,
        folder_path: str,
        poll_interval: float = 3.0,
    ) -> dict[str, Any]:
        async with self._lock:
            key = self._key(workspace_id, node_id)
            await self._stop_entry(key)

            entry = _WatchEntry(workspace_id, node_id, node_title, folder_path, poll_interval)
            self._entries[key] = entry
            entry.task = asyncio.create_task(self._watch_loop(entry))

        return {
            "status": "watching",
            "workspace_id": workspace_id,
            "node_id": node_id,
            "folder_path": folder_path,
        }

    async def unregister(self, workspace_id: str, node_id: str) -> dict[str, Any]:
        async with self._lock:
            await self._stop_entry(self._key(workspace_id, node_id))
        return {"status": "stopped", "workspace_id": workspace_id, "node_id": node_id}

    async def shutdown(self) -> None:
        async with self._lock:
            for key in list(self._entries.keys()):
                await self._stop_entry(key)

    async def _stop_entry(self, key: str) -> None:
        entry = self._entries.pop(key, None)
        if entry is None or entry.task is None:
            return
        entry.task.cancel()
        try:
            await entry.task
        except asyncio.CancelledError:
            pass

    async def _watch_loop(self, entry: _WatchEntry) -> None:
        state_path = Path(entry.folder_path).expanduser() / ".flowlens" / "state.json"
        while True:
            await asyncio.sleep(entry.poll_interval)
            try:
                if not state_path.exists():
                    continue

                raw = state_path.read_text(encoding="utf-8", errors="ignore")
                signature = str(len(raw)) + ":" + raw[-64:]
                if signature == entry.last_signature:
                    continue
                entry.last_signature = signature

                state = json.loads(raw)
                report = self._build_report(entry, state)
                if report is not None:
                    await self._push_message({"type": "observation_report", "report": report})
            except asyncio.CancelledError:
                raise
            except Exception:
                # 读取/解析失败不应中断监听，下一轮继续尝试。
                continue

    def _build_report(self, entry: _WatchEntry, state: dict[str, Any]) -> dict[str, Any] | None:
        report_block = state.get("report")
        status = str(state.get("status", "in_progress")).strip()

        # 1) agent 显式写了 report 块 -> 直接转发为候选报告
        if isinstance(report_block, dict):
            report_type = str(report_block.get("report_type", "candidate_complete"))
            return self._make_payload(
                entry,
                report_type=report_type,
                title=str(report_block.get("title", "观察到新的进展线索")),
                summary=str(report_block.get("summary", state.get("summary", ""))),
                evidence=report_block.get("evidence") or {},
                suggested_actions=report_block.get("suggested_actions") or ["确认完成", "继续观察", "忽略"],
            )

        # 2) 仅 status 表达了关键状态 -> 合成报告
        if status in _STATUS_TO_REPORT_TYPE and status != "in_progress":
            return self._make_payload(
                entry,
                report_type=_STATUS_TO_REPORT_TYPE[status],
                title=self._title_for_status(status),
                summary=str(state.get("summary", "")),
                evidence=state.get("evidence") or {},
                suggested_actions=["确认完成", "继续观察", "忽略"],
            )

        # 3) in_progress 仅作为安静的活动信号，不生成报告
        return None

    @staticmethod
    def _title_for_status(status: str) -> str:
        return {
            "candidate_complete": "观察到该节点可能已完成",
            "blocked": "观察到该节点可能遇到阻塞",
            "drifted": "观察到该节点可能偏离原目标",
            "branched": "观察到该节点可能产生新分支",
            "pending_verification": "该节点进展待你验证",
        }.get(status, "观察到新的进展线索")

    def _make_payload(
        self,
        entry: _WatchEntry,
        report_type: str,
        title: str,
        summary: str,
        evidence: dict[str, Any],
        suggested_actions: list[str],
    ) -> dict[str, Any]:
        if report_type not in _STATUS_TO_REPORT_TYPE:
            report_type = "candidate_complete"

        return {
            "report_id": f"rep_{uuid4().hex[:10]}",
            "workspace_id": entry.workspace_id,
            "node_id": entry.node_id,
            "report_type": report_type,
            "title": title,
            "summary": summary,
            "possible_status": report_type,
            "evidence": {
                "source_label": str(evidence.get("source_label", entry.folder_path)),
                "quote": str(evidence.get("quote", "")),
                "rule": str(evidence.get("rule", "flowlens_state_signal")),
                "confidence": float(evidence.get("confidence", 0.7) or 0.7),
            },
            "suggested_actions": [str(a) for a in suggested_actions],
            "created_at": _now_ts(),
        }
