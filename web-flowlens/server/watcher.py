"""读取授权目录内 v4 Work Thread progress 的轮询 watcher。"""

from __future__ import annotations

import asyncio
import hashlib
import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Awaitable, Callable
from uuid import uuid4

from .protocol import _validate_thread_id, now_ts, resolve_authorized_folder

MessagePusher = Callable[[dict[str, Any]], Awaitable[None]]

STATUS_TO_REPORT_TYPE = {
    "candidate_complete": "candidate_complete",
    "blocked": "blocked",
    "drifted": "drifted",
    "branched": "branched",
    "pending_verification": "pending_verification",
}


@dataclass
class WatchEntry:
    workspace_id: str
    node_id: str
    node_title: str
    folder_path: Path
    poll_interval: float
    thread_id: str | None = None
    state_relative_path: str = ".flowlens/state.json"
    last_signature: str | None = None
    task: asyncio.Task[None] | None = None


class FlowLensWatcher:
    def __init__(self, push_message: MessagePusher) -> None:
        self._push_message = push_message
        self._entries: dict[str, WatchEntry] = {}
        self._lock = asyncio.Lock()

    @property
    def watch_count(self) -> int:
        return len(self._entries)

    @staticmethod
    def _key(workspace_id: str, node_id: str) -> str:
        return f"{workspace_id}::{node_id}"

    async def register_thread(
        self,
        workspace_id: str,
        thread_id: str,
        folder_path: str,
        poll_interval: float = 3.0,
    ) -> dict[str, Any]:
        base = resolve_authorized_folder(folder_path)
        safe_thread_id = _validate_thread_id(thread_id)
        relative_path = f".flowlens/threads/{safe_thread_id}/progress.json"
        state_path = base / relative_path
        if not state_path.is_file():
            raise ValueError(
                "未找到线程级 progress.json，请先生成 Work Thread 协议。",
            )

        key = self._key(workspace_id, f"thread::{safe_thread_id}")
        async with self._lock:
            await self._stop_entry(key)
            entry = WatchEntry(
                workspace_id=workspace_id,
                node_id="thread",
                node_title=base.name,
                folder_path=base,
                poll_interval=max(1.0, min(float(poll_interval), 60.0)),
                thread_id=safe_thread_id,
                state_relative_path=relative_path,
            )
            self._entries[key] = entry
            entry.task = asyncio.create_task(
                self._watch_loop(entry),
                name=f"flowlens-watch:{workspace_id}:thread:{safe_thread_id}",
            )

        return {
            "status": "watching",
            "workspace_id": workspace_id,
            "thread_id": safe_thread_id,
            "folder_path": str(base),
            "schema_version": 3,
        }

    async def unregister_thread(
        self,
        workspace_id: str,
        thread_id: str,
    ) -> dict[str, Any]:
        safe_thread_id = _validate_thread_id(thread_id)
        async with self._lock:
            await self._stop_entry(
                self._key(workspace_id, f"thread::{safe_thread_id}"),
            )
        return {
            "status": "stopped",
            "workspace_id": workspace_id,
            "thread_id": safe_thread_id,
        }

    async def shutdown(self) -> None:
        async with self._lock:
            for key in list(self._entries):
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

    async def _watch_loop(self, entry: WatchEntry) -> None:
        state_path = entry.folder_path / entry.state_relative_path
        while True:
            await asyncio.sleep(entry.poll_interval)
            try:
                raw = state_path.read_bytes()
                signature = hashlib.sha256(raw).hexdigest()
                if signature == entry.last_signature:
                    continue
                state = json.loads(raw.decode("utf-8-sig"))
                if not isinstance(state, dict):
                    continue
                entry.last_signature = signature
                progress_payload, diagnostics = self._build_thread_progress(
                    entry,
                    state,
                )
                await self._push_message(
                    {"type": "thread_progress", "thread": progress_payload},
                )
                for diagnostic in diagnostics:
                    await self._push_message(
                        {"type": "thread_diagnostic", "diagnostic": diagnostic},
                    )
                reports = self._build_reports(entry, state, signature)
                for report in reports:
                    await self._push_message(
                        {"type": "observation_report", "report": report},
                    )
            except asyncio.CancelledError:
                raise
            except (FileNotFoundError, OSError, UnicodeError, json.JSONDecodeError):
                # Agent 可能正在原子替换文件；下一轮自然重试。
                continue

    @staticmethod
    def _build_thread_progress(
        entry: WatchEntry,
        state: dict[str, Any],
    ) -> tuple[dict[str, Any], list[dict[str, Any]]]:
        focuses = {
            str(item.get("node_id")): item
            for item in state.get("focuses", [])
            if isinstance(item, dict) and str(item.get("node_id", "")).strip()
        }
        diagnostics: list[dict[str, Any]] = []
        raw_events = state.get("attention_events", [])
        if not isinstance(raw_events, list):
            diagnostics.append(
                {
                    "workspace_id": entry.workspace_id,
                    "thread_id": entry.thread_id,
                    "code": "invalid_attention_events",
                    "message": "progress.json 的 attention_events 不是数组，观察线索无法读取。",
                },
            )
            raw_events = []
        for event in raw_events[-40:]:
            if not isinstance(event, dict):
                continue
            node_id = str(event.get("node_id", "")).strip()
            event_id = str(event.get("event_id", "")).strip()
            if not node_id:
                diagnostics.append(
                    {
                        "workspace_id": entry.workspace_id,
                        "thread_id": entry.thread_id,
                        "code": "event_missing_node_id",
                        "event_id": event_id,
                        "message": "一个观察事件缺少 node_id，已跳过；请先把观察点分配给该线程。",
                    },
                )
            elif node_id not in focuses:
                diagnostics.append(
                    {
                        "workspace_id": entry.workspace_id,
                        "thread_id": entry.thread_id,
                        "code": "event_node_not_assigned",
                        "event_id": event_id,
                        "node_id": node_id,
                        "message": "观察事件引用了未分配给该线程的 node_id，已跳过。",
                    },
                )
        return (
            {
                "workspace_id": entry.workspace_id,
                "thread_id": entry.thread_id,
                "status": str(state.get("status", "waiting_for_agent")),
                "binding_status": str(
                    state.get("binding_status", "waiting_for_agent"),
                ),
                "summary": str(state.get("summary", "")),
                "focus_count": len(focuses),
                "attention_event_count": len(raw_events),
                "last_activity_at": int(
                    state.get("last_activity_at")
                    or state.get("updated_at")
                    or now_ts(),
                ),
                "updated_at": int(state.get("updated_at") or now_ts()),
                "diagnostic_count": len(diagnostics),
            },
            diagnostics,
        )

    def _build_reports(
        self,
        entry: WatchEntry,
        state: dict[str, Any],
        signature: str,
    ) -> list[dict[str, Any]]:
        return self._build_thread_reports(entry, state, signature)

    def _build_thread_reports(
        self,
        entry: WatchEntry,
        state: dict[str, Any],
        signature: str,
    ) -> list[dict[str, Any]]:
        raw_events = state.get("attention_events", [])
        if not isinstance(raw_events, list):
            return []
        focuses = {
            str(item.get("node_id")): item
            for item in state.get("focuses", [])
            if isinstance(item, dict) and item.get("node_id")
        }
        event_type_map = {
            "progress": "pending_verification",
            "checkpoint": "candidate_complete",
            "decision_needed": "pending_verification",
            "blocked": "blocked",
            "drifted": "drifted",
            "branched": "branched",
        }
        reports: list[dict[str, Any]] = []
        for index, event in enumerate(raw_events[-40:]):
            if not isinstance(event, dict):
                continue
            node_id = str(event.get("node_id", "")).strip()
            if not node_id or node_id not in focuses:
                continue
            event_type = str(event.get("event_type", "progress")).strip()
            report_type = event_type_map.get(event_type, "pending_verification")
            focus = focuses.get(node_id, {})
            event_id = str(event.get("event_id", "")).strip()
            payload_entry = WatchEntry(
                workspace_id=entry.workspace_id,
                node_id=node_id,
                node_title=str(focus.get("title", entry.node_title)),
                folder_path=entry.folder_path,
                poll_interval=entry.poll_interval,
                thread_id=entry.thread_id,
                state_relative_path=entry.state_relative_path,
            )
            reports.append(
                self._make_payload(
                    entry=payload_entry,
                    report_type=report_type,
                    title=str(event.get("title") or self._title_for_status(report_type)),
                    summary=str(event.get("summary", focus.get("summary", ""))),
                    evidence=event.get("evidence") or {},
                    suggested_actions=event.get("suggested_actions")
                    or ["现在查看", "稍后提醒", "忽略这条线索"],
                    report_id=event_id or f"attention_{signature[:10]}_{index}",
                    created_at=int(event.get("created_at") or state.get("updated_at") or now_ts()),
                ),
            )
        return reports

    @staticmethod
    def _title_for_status(status: str) -> str:
        return {
            "candidate_complete": "这个观察点可能已经完成",
            "blocked": "这个观察点可能需要帮助才能继续",
            "drifted": "这个观察点的工作方向出现了变化",
            "branched": "这个观察点出现了新的工作分支",
            "pending_verification": "这个观察点有新的进展值得查看",
        }.get(status, "发现了新的观察线索")

    @staticmethod
    def _make_payload(
        entry: WatchEntry,
        report_type: str,
        title: str,
        summary: str,
        evidence: dict[str, Any],
        suggested_actions: list[Any],
        report_id: str,
        created_at: int,
    ) -> dict[str, Any]:
        if report_type not in STATUS_TO_REPORT_TYPE:
            report_type = "candidate_complete"
        try:
            confidence = float(evidence.get("confidence", 0.7) or 0.7)
        except (TypeError, ValueError):
            confidence = 0.7

        payload = {
            "report_id": report_id or f"rep_{uuid4().hex[:12]}",
            "workspace_id": entry.workspace_id,
            "node_id": entry.node_id,
            "report_type": report_type,
            "title": title,
            "summary": summary,
            "possible_status": report_type,
            "evidence": {
                "source_label": str(
                    evidence.get("source_label", entry.folder_path),
                ),
                "quote": str(evidence.get("quote", "")),
                "rule": str(
                    evidence.get("rule", "flowlens_state_signal"),
                ),
                "confidence": max(0.0, min(confidence, 1.0)),
            },
            "suggested_actions": [str(action) for action in suggested_actions],
            "created_at": created_at,
        }
        if entry.thread_id:
            payload["thread_id"] = entry.thread_id
        return payload
