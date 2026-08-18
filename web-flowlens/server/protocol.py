"""生成并维护项目目录中的 `.flowlens` 进展协议。"""

from __future__ import annotations

import json
import os
import re
from datetime import datetime, timezone
from pathlib import Path
from typing import Any


def now_ts() -> int:
    return int(datetime.now(timezone.utc).timestamp())


def resolve_authorized_folder(folder_path: str) -> Path:
    folder = Path(folder_path).expanduser()
    try:
        resolved = folder.resolve(strict=True)
    except FileNotFoundError as error:
        raise ValueError("项目文件夹不存在，请先创建后再绑定。") from error
    if not resolved.is_dir():
        raise ValueError("绑定路径必须是一个项目文件夹。")
    return resolved


def _atomic_write_text(path: Path, content: str) -> None:
    temporary = path.with_suffix(f"{path.suffix}.tmp")
    temporary.write_text(content, encoding="utf-8")
    os.replace(temporary, path)


def _load_existing_state(path: Path) -> dict[str, Any] | None:
    if not path.exists():
        return None
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return None
    return value if isinstance(value, dict) else None


# v4 keeps the canonical Observation Journey/Map in FlowLens. A folder only
# owns one or more local Work Threads, so moving a subtask never moves the map.
THREAD_ID_PATTERN = re.compile(r"^[A-Za-z0-9_-]{1,160}$")

THREAD_DISPATCHER_SKILL = """# FlowLens Work Thread Dispatcher

This folder may participate in more than one FlowLens Observation Journey or Work Thread.
Do not assume that the whole Observation Journey belongs to this folder.

When the user asks you to update FlowLens:

1. Open `.flowlens/connections/` and identify the requested `thread_id`.
2. Read `.flowlens/threads/<thread_id>/SKILL.md` before doing any FlowLens work.
3. Only update files inside that thread directory.
4. Keep the user's normal source files and the FlowLens protocol independent.

FlowLens does not call an LLM API for this protocol. The AI Agent already
working with the user supplies the project understanding and summaries.
"""


def _validate_thread_id(thread_id: str) -> str:
    value = thread_id.strip()
    if not THREAD_ID_PATTERN.fullmatch(value):
        raise ValueError("thread_id 只能包含字母、数字、下划线和短横线。")
    return value


def _thread_skill_text(
    *,
    journey_id: str,
    thread_id: str,
    thread_title: str,
    agent_name: str,
    bootstrap_mode: bool,
) -> str:
    bootstrap_section = f"""
## 初始化观察地图

只生成用户与当前对话已经商量好的下一步，或项目计划中尚未完成且近期准备推进的事项。
已完成成果、项目结构、技术栈、模块清单和没有下一步动作的宽泛主题只能作为背景，不能成为观察点。

- 生成 2–5 个观察点；标题、描述、下一步动作和结束信号均使用简体中文。
- 标题不超过 18 个汉字；描述不超过 80 个汉字。
- `next_action` 写近期动作；`completion_signal` 写可观察的结束信号，而非正式验收标准。
- 初始状态通常为 `not_started`；已经实际开始执行时才使用 `in_progress`。
- AI 推断的方向使用 `source_kind: agent_inference`，并令 `needs_user_confirmation` 为 `true`。
- 没有真实下一步时不要编造，返回 `initialization_status: needs_user_direction` 和空 `focuses`。

将 `bootstrap-result.json` 原子写为有效 UTF-8 JSON：

```json
{{
  "schema_version": 4,
  "journey_id": "{journey_id}",
  "thread_id": "{thread_id}",
  "initialization_status": "ready",
  "title": "简短的中文观察旅程名称",
  "summary": "已有背景、准备推进的方向和仍需确认的事项。",
  "focuses": [
    {{
      "local_focus_id": "stable-local-id",
      "title": "验证登录引导",
      "description": "首次登录流程已经具备，需要确认真实用户能否顺利完成。",
      "next_action": "邀请测试用户完成首次登录并记录中断位置。",
      "completion_signal": "形成测试记录和下一轮问题清单。",
      "attention_kind": "focus",
      "status": "not_started",
      "source_kind": "agreed_next_step",
      "needs_user_confirmation": false,
      "evidence": ["README.md"]
    }}
  ],
  "open_questions": [],
  "recent_artifacts": [],
  "generated_at": 1700000000
}}
```

`source_kind` 只能是 `agreed_next_step`、`project_plan` 或 `agent_inference`。
""" if bootstrap_mode else ""

    return f"""---
name: flowlens-observe-thread
description: 将当前 AI 对话绑定为一个 FlowLens 工作线程，生成面向未来的中文观察点，并按明确状态与事件规则维护进展。用于用户粘贴 FlowLens 绑定指令、初始化观察地图、同步已分配观察点或要求本对话持续报告重要变化时。
---

# FlowLens 工作线程观察协议

## 线程身份

- 观察旅程：`{journey_id}`
- 工作线程：`{thread_id}`
- 线程名称：{thread_title}
- AI Agent：{agent_name}

工作线程对应当前这一段连续的 AI 对话上下文；工作文件夹只是项目与协议文件的存放位置。
同一文件夹可以有多个线程。只维护当前线程目录，不要修改其他线程。

所有用户可见标题、摘要、观察点和事件使用简体中文。英文资料必须用中文概括；路径和代码标识符可保留原文。

## 每次更新前读取

第一次绑定以及此后每次准备写入前，依次读取当前 `SKILL.md`、`bootstrap-request.json`、
`context.md` 和 `progress.json`。以磁盘中的最新观察点分配为准，不要只依赖较早的对话记忆。
若 `journey_id` 或 `thread_id` 不一致，停止写入并告知用户。

第一次收到绑定指令时，在 `progress.json` 中写入 `binding_status: bound`、`bound_at` 和
`last_activity_at`，成功写入后再告诉用户线程已经绑定。
{bootstrap_section}
## 持续维护进展

只有 `context.md` 和 `progress.json` 中带有规范 `node_id` 的观察点才属于本线程。
如果没有已分配观察点，将线程状态写为 `needs_assignment`，只更新摘要和最后活动时间；
不要编造 `node_id`，也不要创建无法归属到地图的事件。

完成一个有意义的工作单元后，原子更新 `progress.json`：

- 保留身份字段，更新不超过 160 个汉字的 `summary`。
- 更新相关 `focuses` 的状态、摘要、证据和 `updated_at`。
- 更新 `last_activity_at`，即使本次没有观察事件。
- 仅在满足下述条件时向 `attention_events` 追加事件。
- 同步向 `events.jsonl` 追加审计记录，并在 `artifacts.json` 维护重要产物索引。

## 状态标准

- `not_started` → `in_progress`：用户与 AI 已经开始执行下一步动作。
- `in_progress` → `pending_verification`：出现阶段结果，而且现在查看会影响下一步。
- 任意活动状态 → `blocked`：没有用户输入、权限或外部条件变化就无法继续。
- 任意活动状态 → `drifted`：实际目标或范围明显偏离原观察点。
- 任意活动状态 → `branched`：出现值得独立跟踪的新方向。
- `in_progress` / `pending_verification` → `candidate_complete`：约定工作已完成且有可复核证据。
- `blocked` → `in_progress`：阻塞条件已经解除。

不要写入 `verified_complete`；该状态只能由用户在 FlowLens 中确认。

## 观察事件触发标准

观察事件表示用户现在可能需要切换注意力，不是普通进度日志：

- `progress`：有阶段产物需要用户现在查看；普通编码、命令完成或测试通过不创建。
- `checkpoint`：当前观察点约定的工作看起来已经完成，并有证据可复核。
- `decision_needed`：存在两个或更多会改变方向、范围或方案的合理选项，需要用户选择。
- `blocked`：当前工作无法继续，需要用户、权限或外部条件介入。
- `drifted`：实际工作已明显偏离原观察点，需要决定修改地图还是回到原方向。
- `branched`：出现新的独立工作方向，建议新增观察点。

每个事件必须包含新的且永不复用的 `event_id`、当前 `focuses` 中真实存在的 `node_id`、
`event_type`、中文 `title`、中文 `summary`、`created_at` 和可复核 `evidence`。
事件写入后保持不可变；情况变化时追加新事件。

如果一个产物值得用户查看，除更新 `artifacts.json` 外，还必须把对应事件追加到
`progress.json.attention_events`；单独修改 `artifacts.json` 不会触发观察线索。

## 写入前自检

确认 JSON 为有效 UTF-8 并原子替换；身份字段不变；时间为 Unix 秒；事件 `node_id`
存在于当前 `focuses`；`event_id` 唯一；状态与事件类型一致；普通进展不滥发事件。

写入后简短告诉用户：更新了哪个观察点、当前状态，以及本次是否创建了需要其注意的观察事件。
"""


def _merge_thread_focuses(
    existing: list[Any],
    incoming: list[dict[str, Any]],
) -> list[dict[str, Any]]:
    previous_by_id = {
        str(item.get("node_id")): item
        for item in existing
        if isinstance(item, dict) and item.get("node_id")
    }
    merged: list[dict[str, Any]] = []
    for focus in incoming:
        node_id = str(focus.get("node_id", "")).strip()
        if not node_id:
            continue
        previous = previous_by_id.get(node_id, {})
        merged.append(
            {
                "node_id": node_id,
                "title": str(focus.get("title", previous.get("title", ""))),
                "description": str(
                    focus.get("description", previous.get("description", "")),
                ),
                "next_action": str(
                    focus.get("next_action", previous.get("next_action", "")),
                ),
                "completion_signal": str(
                    focus.get(
                        "completion_signal",
                        previous.get("completion_signal", ""),
                    ),
                ),
                "source_kind": str(
                    focus.get("source_kind", previous.get("source_kind", "")),
                ),
                "needs_user_confirmation": bool(
                    focus.get(
                        "needs_user_confirmation",
                        previous.get("needs_user_confirmation", False),
                    ),
                ),
                "attention_kind": str(
                    focus.get(
                        "attention_kind",
                        previous.get("attention_kind", "focus"),
                    ),
                ),
                "status": str(
                    previous.get("status", focus.get("status", "in_progress")),
                ),
                "summary": str(previous.get("summary", "")),
                "updated_at": int(previous.get("updated_at") or now_ts()),
            },
        )
    return merged


def generate_thread_protocol_files(
    *,
    folder_path: str,
    journey_id: str,
    journey_title: str,
    thread_id: str,
    thread_title: str,
    agent_name: str,
    context_summary: str,
    focuses: list[dict[str, Any]],
    bootstrap_mode: bool,
    context_sources: list[str] | None = None,
    binding_mode: str = "existing_conversation",
    conversation_ref: str = "",
) -> dict[str, Any]:
    """Create/update a namespaced v4 protocol for one AI conversation thread."""

    base = resolve_authorized_folder(folder_path)
    context_sources = context_sources or []
    safe_thread_id = _validate_thread_id(thread_id)
    flowlens_dir = base / ".flowlens"
    connections_dir = flowlens_dir / "connections"
    thread_dir = flowlens_dir / "threads" / safe_thread_id
    connections_dir.mkdir(parents=True, exist_ok=True)
    thread_dir.mkdir(parents=True, exist_ok=True)

    dispatcher_path = flowlens_dir / "SKILL.md"
    connection_path = connections_dir / f"{safe_thread_id}.json"
    thread_skill_path = thread_dir / "SKILL.md"
    context_path = thread_dir / "context.md"
    progress_path = thread_dir / "progress.json"
    events_path = thread_dir / "events.jsonl"
    artifacts_path = thread_dir / "artifacts.json"
    bootstrap_request_path = thread_dir / "bootstrap-request.json"
    changed: list[str] = []

    _atomic_write_text(dispatcher_path, THREAD_DISPATCHER_SKILL)
    changed.append(str(dispatcher_path))

    connection = {
        "schema_version": 4,
        "journey_id": journey_id,
        "journey_title": journey_title,
        "thread_id": safe_thread_id,
        "thread_title": thread_title,
        "agent_name": agent_name,
        "folder_path": str(base),
        "bootstrap_mode": bootstrap_mode,
        "binding_mode": binding_mode,
        "conversation_ref": conversation_ref,
        "node_ids": [
            str(item.get("node_id"))
            for item in focuses
            if item.get("node_id")
        ],
        "updated_at": now_ts(),
    }
    _atomic_write_text(
        connection_path,
        json.dumps(connection, ensure_ascii=False, indent=2),
    )
    changed.append(str(connection_path))

    _atomic_write_text(
        thread_skill_path,
        _thread_skill_text(
            journey_id=journey_id,
            thread_id=safe_thread_id,
            thread_title=thread_title,
            agent_name=agent_name,
            bootstrap_mode=bootstrap_mode,
        ),
    )
    changed.append(str(thread_skill_path))

    focus_lines = "\n".join(
        (
            f"- `{focus.get('node_id')}` — {focus.get('title', '未命名观察点')}: "
            f"{focus.get('description', '')}\n"
            f"  - 下一步：{focus.get('next_action', '') or '等待用户与 AI 明确'}\n"
            f"  - 结束信号：{focus.get('completion_signal', '') or '等待补充'}"
        )
        for focus in focuses
    ) or "- 尚未分配观察点。绑定成功后等待用户在 FlowLens 地图中完成分配。"
    source_lines = "\n".join(f"- `{source}`" for source in context_sources)
    if not source_lines:
        source_lines = "- 尚无自动扫描来源；按项目指南与当前对话谨慎判断。"
    _atomic_write_text(
        context_path,
        (
            "# FlowLens Work Thread Context\n\n"
            f"- Observation Journey: {journey_title} (`{journey_id}`)\n"
            f"- Work Thread: {thread_title} (`{safe_thread_id}`)\n"
            f"- AI Agent: {agent_name}\n"
            f"- Conversation binding: {binding_mode}"
            f"{f' (`{conversation_ref}`)' if conversation_ref else ''}\n\n"
            "## Current Observation Journey summary\n\n"
            f"{context_summary or '尚未形成稳定概要。'}\n\n"
            "## Indexed context sources\n\n"
            f"{source_lines}\n\n"
            "## Relevant map nodes\n\n"
            f"{focus_lines}\n"
        ),
    )
    changed.append(str(context_path))

    existing_progress = _load_existing_state(progress_path) or {}
    identity_matches = (
        existing_progress.get("schema_version") == 4
        and existing_progress.get("journey_id") == journey_id
        and existing_progress.get("thread_id") == safe_thread_id
    )
    if not identity_matches:
        existing_progress = {}
    binding_status = str(
        existing_progress.get("binding_status", "waiting_for_agent"),
    )
    default_status = "waiting_for_agent"
    if binding_status == "bound":
        default_status = "active" if focuses else "needs_assignment"
    existing_status = str(existing_progress.get("status", "")).strip()
    if existing_status in {"waiting_for_agent", "needs_assignment", "active", ""}:
        thread_status = default_status
    else:
        thread_status = existing_status
    progress = {
        "schema_version": 4,
        "journey_id": journey_id,
        "thread_id": safe_thread_id,
        "status": thread_status,
        "binding_status": binding_status,
        "bound_at": existing_progress.get("bound_at"),
        "summary": existing_progress.get("summary", context_summary),
        "focuses": _merge_thread_focuses(
            existing_progress.get("focuses", []),
            focuses,
        ),
        "attention_events": existing_progress.get("attention_events", []),
        "last_activity_at": existing_progress.get("last_activity_at"),
        "updated_at": now_ts(),
    }
    _atomic_write_text(
        progress_path,
        json.dumps(progress, ensure_ascii=False, indent=2),
    )
    changed.append(str(progress_path))

    if not events_path.exists():
        events_path.touch()
        changed.append(str(events_path))
    if not artifacts_path.exists():
        _atomic_write_text(
            artifacts_path,
            json.dumps(
                {
                    "schema_version": 4,
                    "journey_id": journey_id,
                    "thread_id": safe_thread_id,
                    "items": [],
                    "updated_at": now_ts(),
                },
                ensure_ascii=False,
                indent=2,
            ),
        )
        changed.append(str(artifacts_path))

    bootstrap_request = {
        "schema_version": 4,
        "journey_id": journey_id,
        "journey_title": journey_title,
        "thread_id": safe_thread_id,
        "thread_title": thread_title,
        "mode": "initialize_journey" if bootstrap_mode else "observe_thread",
        "context_summary": context_summary,
        "context_sources": context_sources,
        "binding_mode": binding_mode,
        "conversation_ref": conversation_ref,
        "requested_at": now_ts(),
    }
    _atomic_write_text(
        bootstrap_request_path,
        json.dumps(bootstrap_request, ensure_ascii=False, indent=2),
    )
    changed.append(str(bootstrap_request_path))

    relative_skill = f".flowlens/threads/{safe_thread_id}/SKILL.md"
    relative_request = f".flowlens/threads/{safe_thread_id}/bootstrap-request.json"
    relative_result = f".flowlens/threads/{safe_thread_id}/bootstrap-result.json"
    if bootstrap_mode:
        instruction = (
            "请在我们准备持续推进这项工作的当前 AI 对话中执行："
            f"读取 `{relative_skill}` 和 `{relative_request}`，先把本对话绑定为工作线程，"
            "再根据我们已经商量好的下一步生成中文观察点，"
            f"并按协议写入 `{relative_result}`。如果还没有明确下一步，请不要编造，直接告诉我先讨论方向。"
        )
    elif binding_status == "bound":
        instruction = (
            "请在已经绑定的同一 AI 对话中重新读取 "
            f"`{relative_skill}`、`{relative_request}` 和线程 `context.md`，"
            "同步最新分配的观察点，并继续按协议更新进展。"
        )
    else:
        instruction = (
            "请在你要绑定的 AI 对话中执行："
            f"读取 `{relative_skill}` 和 `{relative_request}`，把当前对话绑定为这个工作线程，"
            "并从现在起按协议维护进展。新开 AI 对话时必须创建新的 FlowLens 工作线程。"
        )

    return {
        "status": "ok",
        "schema_version": 4,
        "journey_id": journey_id,
        "thread_id": safe_thread_id,
        "folder_path": str(base),
        "thread_dir": str(thread_dir),
        "created_or_updated": changed,
        "instruction": instruction,
        "bootstrap_result_path": str(thread_dir / "bootstrap-result.json"),
    }


def read_thread_bootstrap_result(
    *,
    folder_path: str,
    journey_id: str,
    thread_id: str,
) -> dict[str, Any]:
    base = resolve_authorized_folder(folder_path)
    safe_thread_id = _validate_thread_id(thread_id)
    result_path = (
        base / ".flowlens" / "threads" / safe_thread_id / "bootstrap-result.json"
    )
    if not result_path.is_file():
        return {
            "status": "waiting",
            "ready": False,
            "thread_id": safe_thread_id,
            "result_path": str(result_path),
        }
    try:
        result = json.loads(result_path.read_text(encoding="utf-8-sig"))
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        return {
            "status": "invalid",
            "ready": False,
            "thread_id": safe_thread_id,
            "result_path": str(result_path),
            "error": f"bootstrap-result.json 不是有效 JSON：{error}",
        }
    if not isinstance(result, dict):
        raise ValueError("bootstrap-result.json 顶层必须是 JSON 对象。")
    if result.get("journey_id") != journey_id:
        raise ValueError("bootstrap-result.json 的 journey_id 与当前观察旅程不一致。")
    if result.get("thread_id") != safe_thread_id:
        raise ValueError("bootstrap-result.json 的 thread_id 与当前工作线程不一致。")
    focuses = result.get("focuses")
    if not isinstance(focuses, list):
        raise ValueError("bootstrap-result.json 的 focuses 必须是数组。")
    initialization_status = str(
        result.get("initialization_status", "ready"),
    ).strip()
    if initialization_status == "needs_user_direction" and not focuses:
        return {
            "status": "needs_user_direction",
            "ready": True,
            "thread_id": safe_thread_id,
            "result_path": str(result_path),
            "result": result,
        }
    if not focuses:
        raise ValueError(
            "没有下一步时请使用 initialization_status=needs_user_direction；"
            "否则 bootstrap-result.json 至少需要一个 focus。",
        )
    if len(focuses) > 5:
        raise ValueError("bootstrap-result.json 最多包含 5 个初始观察点。")
    warnings: list[str] = []
    for index, focus in enumerate(focuses):
        if not isinstance(focus, dict) or not str(focus.get("title", "")).strip():
            raise ValueError(f"focuses[{index}] 缺少有效 title。")
        title = str(focus.get("title", "")).strip()
        description = str(focus.get("description", "")).strip()
        if len(title) > 36:
            warnings.append(f"focuses[{index}] 标题偏长，建议压缩到 18 个汉字以内。")
        if len(description) > 160:
            warnings.append(f"focuses[{index}] 描述偏长，建议压缩到 80 个汉字以内。")
        if not re.search(r"[\u4e00-\u9fff]", f"{title}{description}"):
            warnings.append(f"focuses[{index}] 未使用中文概括。")
        if not str(focus.get("next_action", "")).strip():
            warnings.append(f"focuses[{index}] 缺少 next_action。")
        if not str(focus.get("completion_signal", "")).strip():
            warnings.append(f"focuses[{index}] 缺少 completion_signal。")
    if warnings:
        result["validation_warnings"] = warnings
    return {
        "status": "ready",
        "ready": True,
        "thread_id": safe_thread_id,
        "result_path": str(result_path),
        "result": result,
    }
