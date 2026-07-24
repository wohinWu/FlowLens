from __future__ import annotations

import asyncio
import json
from datetime import datetime
from uuid import uuid4

from fastapi import FastAPI, HTTPException, Request, WebSocket, WebSocketDisconnect

from agent_jobs import AgentJobService
from chatgpt_session import ChatGPTSessionManager
from flowlens_watcher import FlowLensWatcher
from progress_evaluation_llm import AIHubMixProgressEvaluator
from schemas import (
    ConversationMessage,
    ConversationWindow,
    FlowLensRegisterRequest,
    FlowLensSkillRequest,
    FlowLensUnregisterRequest,
    GeneratePointsRequest,
    JobAcceptedResponse,
    JobStatusResponse,
    ManualSightingRequest,
    ObservationReportPayload,
    ProgressContextBindRequest,
    ProgressNode,
    ProgressEvaluationJobRequest,
    ProgressRole,
    ProgressRules,
    ReportEvidence,
    StartSessionRequest,
    TaskDecompositionConstraints,
    TaskDecompositionContext,
    TaskDecompositionJobRequest,
    TaskDecompositionUserInput,
)
from skill_generator import generate_skill_files
from ws_hub import WebSocketHub

app = FastAPI(title="FlowLens Backend Service")
ws_hub = WebSocketHub()
session_manager = ChatGPTSessionManager(user_data_dir="./playwright_profile")
job_service = AgentJobService()
watcher = FlowLensWatcher(ws_hub.broadcast)
_manual_evaluator = AIHubMixProgressEvaluator()

# 会话级消息缓存（用于构建 progress-evaluation 的 conversation_window）
_conversation_messages: list[ConversationMessage] = []
_max_conversation_messages = 20
_window_id = "playwright_chat_window_01"
_message_seq = 0
_evaluation_task: asyncio.Task | None = None

# 会话级上下文绑定（由 Unity 主动传入当前子任务内容）
_bound_progress_context: ProgressContextBindRequest | None = None


@app.get("/health")
async def health() -> dict:
    return {"status": "ok"}


@app.post("/start-session")
async def start_session(request: StartSessionRequest) -> dict:
    return await session_manager.start_session(str(request.url), _handle_session_message)


@app.post("/agent/task-decomposition/jobs", status_code=202)
async def create_task_decomposition_job(
    request: TaskDecompositionJobRequest,
) -> JobAcceptedResponse:
    return await job_service.create_task_decomposition_job(request)


@app.post("/agent/progress-evaluation/jobs", status_code=202)
async def create_progress_evaluation_job(
    request: ProgressEvaluationJobRequest,
) -> JobAcceptedResponse:
    return await job_service.create_progress_evaluation_job(request)


@app.post("/agent/progress-context")
async def bind_progress_context(request: ProgressContextBindRequest) -> dict:
    global _bound_progress_context, _window_id
    # 前端绑定“当前要判定的子任务”，后续抓到 assistant 回复时按这个任务判定。
    _bound_progress_context = request
    _window_id = request.window_id or _window_id
    return {
        "status": "ok",
        "journey_id": request.journey_id,
        "node_id": request.node.node_id,
        "window_id": _window_id,
    }


@app.get("/agent/jobs/{job_id}")
async def get_agent_job(job_id: str) -> JobStatusResponse:
    response = await job_service.get_job(job_id)
    if response is None:
        raise HTTPException(status_code=404, detail=f"job not found: {job_id}")
    return response


# ============================================================
# FlowLens 新增端点
# ============================================================


@app.post("/workspace/generate-points", status_code=202)
async def generate_points(request: GeneratePointsRequest) -> JobAcceptedResponse:
    """今日目标 -> 生成候选观察点（内部复用任务拆分；客户端轮询 /agent/jobs/{id}）。"""
    job_request = TaskDecompositionJobRequest(
        request_id=f"req_points_{uuid4().hex[:10]}",
        journey_id=request.workspace_id,
        parent_node_id=request.parent_node_id,
        context=TaskDecompositionContext(
            journey_name=request.title,
            journey_goal=request.goal,
            parent_node_title=request.title,
            parent_node_description=request.goal,
            existing_sibling_titles=[],
            available_roles=[],
        ),
        user_input=TaskDecompositionUserInput(raw_description=request.goal),
        constraints=TaskDecompositionConstraints(
            target_subtask_count_min=request.target_count_min,
            target_subtask_count_max=request.target_count_max,
            language=request.language,
        ),
    )
    return await job_service.create_task_decomposition_job(job_request)


@app.post("/agent/flowlens/skill")
async def create_flowlens_skill(request: FlowLensSkillRequest) -> dict:
    result = generate_skill_files(
        folder_path=request.folder_path,
        workspace_id=request.workspace_id,
        node_id=request.node_id,
        node_title=request.node_title,
        node_description=request.node_description,
    )
    if request.register_watch:
        await watcher.register(
            workspace_id=request.workspace_id,
            node_id=request.node_id,
            node_title=request.node_title,
            folder_path=request.folder_path,
            poll_interval=request.poll_interval_sec,
        )
        result["watching"] = True
    return result


@app.post("/agent/flowlens/register")
async def register_flowlens_folder(request: FlowLensRegisterRequest) -> dict:
    return await watcher.register(
        workspace_id=request.workspace_id,
        node_id=request.node_id,
        node_title=request.node_title,
        folder_path=request.folder_path,
        poll_interval=request.poll_interval_sec,
    )


@app.post("/agent/flowlens/unregister")
async def unregister_flowlens_folder(request: FlowLensUnregisterRequest) -> dict:
    return await watcher.unregister(request.workspace_id, request.node_id)


@app.post("/agent/manual-sighting")
async def manual_sighting(request: ManualSightingRequest) -> ObservationReportPayload:
    """手动粘贴摘要 -> 跑进展判定 -> 返回候选报告（同时经 WS 推送）。"""
    report = _build_manual_report(request)
    await ws_hub.broadcast({"type": "observation_report", "report": report.model_dump()})
    return report


def _build_manual_report(request: ManualSightingRequest) -> ObservationReportPayload:
    eval_payload = {
        "request_id": f"req_manual_{uuid4().hex[:10]}",
        "journey_id": request.workspace_id,
        "node": {
            "node_id": request.node_id,
            "title": request.node_title,
            "description": request.node_description,
            "status": "in_progress",
            "assigned_role_id": None,
        },
        "role": {"role_id": "manual", "name": "Manual"},
        "conversation_window": {
            "window_id": f"manual_{request.node_id}",
            "captured_at": int(datetime.utcnow().timestamp()),
            "messages": [
                {
                    "message_id": "m1",
                    "speaker": "assistant",
                    "text": request.summary_text,
                    "timestamp": int(datetime.utcnow().timestamp()),
                }
            ],
        },
        "rules": request.rules.model_dump() if hasattr(request.rules, "model_dump") else request.rules.dict(),
    }

    llm = None
    try:
        llm = _manual_evaluator.evaluate(eval_payload)
    except Exception:
        llm = None

    now = int(datetime.utcnow().timestamp())
    report_id = f"rep_{uuid4().hex[:10]}"

    if llm:
        completion = bool(llm.get("completion_detected"))
        report_type = "candidate_complete" if completion else "pending_verification"
        ev = llm.get("evidence", {}) or {}
        return ObservationReportPayload(
            report_id=report_id,
            workspace_id=request.workspace_id,
            node_id=request.node_id,
            report_type=report_type,
            title="观察到该节点可能已完成" if completion else "该节点进展待你验证",
            summary=str(llm.get("summary", request.summary_text[:200])),
            possible_status=report_type,
            evidence=ReportEvidence(
                source_label=str(ev.get("source_role_id", "manual")),
                quote=str(ev.get("quote", "")),
                rule=str(ev.get("rule", "manual_sighting")),
                confidence=float(ev.get("confidence", 0.6) or 0.6),
            ),
            suggested_actions=[str(x) for x in (llm.get("suggested_actions") or ["确认完成", "标记待验证", "继续观察"])],
            created_at=now,
        )

    # LLM 不可用时的确定性兜底报告
    return ObservationReportPayload(
        report_id=report_id,
        workspace_id=request.workspace_id,
        node_id=request.node_id,
        report_type="pending_verification",
        title="该节点进展待你验证",
        summary=request.summary_text[:200],
        possible_status="pending_verification",
        evidence=ReportEvidence(source_label="manual", quote=request.summary_text[:120], rule="manual_sighting", confidence=0.5),
        suggested_actions=["确认完成", "标记待验证", "继续观察"],
        created_at=now,
    )


@app.websocket("/ws")
async def websocket_endpoint(websocket: WebSocket) -> None:
    await ws_hub.connect(websocket)
    try:
        while True:
            await websocket.receive_text()
    except WebSocketDisconnect:
        pass
    finally:
        await ws_hub.disconnect(websocket)


@app.post("/agent/event")
async def agent_event(request: Request) -> dict:
    payload = await request.json()
    payload_text = json.dumps(payload, ensure_ascii=False)
    print(f"[POST /agent/event] recv: {payload_text[:500]}")

    return {
        "events": [
            {
                "type": "map_update_proposal",
                "nodeId": "n1",
                "proposedStatus": "completed",
                "confidence": 0.9,
                "evidence": {
                    "sourceRoleId": "python-agent",
                    "quote": "done",
                    "rule": "python_echo_ok",
                    "confidence": 0.9,
                },
            }
        ]
    }


async def _handle_session_message(payload: dict) -> None:
    global _evaluation_task
    await ws_hub.broadcast(payload)

    msg_type = str(payload.get("type", ""))
    if msg_type not in {"user_message", "assistant_message"}:
        return

    speaker = "user" if msg_type == "user_message" else "assistant"
    text = str(payload.get("text", "")).strip()
    if not text:
        return

    _append_conversation_message(
        speaker=speaker,
        text=text,
        timestamp_iso=str(payload.get("timestamp", "")),
    )

    # 只在 assistant 新回复时触发判定，避免 user 消息频繁触发。
    if msg_type != "assistant_message":
        return

    if _evaluation_task is not None and not _evaluation_task.done():
        _evaluation_task.cancel()
    _evaluation_task = asyncio.create_task(_run_progress_evaluation_once())


def _append_conversation_message(speaker: str, text: str, timestamp_iso: str) -> None:
    global _message_seq
    _message_seq += 1
    _conversation_messages.append(
        ConversationMessage(
            message_id=f"m{_message_seq}",
            speaker=speaker,
            text=text,
            timestamp=_safe_iso_to_unix(timestamp_iso),
        )
    )
    if len(_conversation_messages) > _max_conversation_messages:
        del _conversation_messages[:-_max_conversation_messages]


async def _run_progress_evaluation_once() -> None:
    req = _build_progress_request_from_conversation()
    accepted = await job_service.create_progress_evaluation_job(req)

    await ws_hub.broadcast(
        {
            "type": "progress_evaluation_job_created",
            "job_id": accepted.job_id,
            "job_type": accepted.job_type,
            "status": accepted.status,
            "created_at": accepted.created_at,
        }
    )

    result = await _wait_for_job_result(accepted.job_id, timeout_sec=8.0)
    if result is None:
        await ws_hub.broadcast(
            {
                "type": "progress_evaluation_job_timeout",
                "job_id": accepted.job_id,
            }
        )
        return

    await ws_hub.broadcast(
        {
            "type": "progress_evaluation_result",
            "job_id": result.job_id,
            "job_type": result.job_type,
            "status": result.status,
            "created_at": result.created_at,
            "updated_at": result.updated_at,
            "result": result.result,
            "error": (
                result.error.model_dump()
                if result.error is not None and hasattr(result.error, "model_dump")
                else (result.error.dict() if result.error is not None else None)
            ),
        }
    )


async def _wait_for_job_result(job_id: str, timeout_sec: float) -> JobStatusResponse | None:
    deadline = asyncio.get_running_loop().time() + timeout_sec
    while asyncio.get_running_loop().time() < deadline:
        status = await job_service.get_job(job_id)
        if status is None:
            return None
        if status.status in {"succeeded", "failed"}:
            return status
        await asyncio.sleep(0.2)
    return None


def _build_progress_request_from_conversation() -> ProgressEvaluationJobRequest:
    if _bound_progress_context is not None:
        return ProgressEvaluationJobRequest(
            request_id=f"req_progress_{uuid4().hex[:10]}",
            journey_id=_bound_progress_context.journey_id,
            node=_bound_progress_context.node,
            role=_bound_progress_context.role,
            conversation_window=ConversationWindow(
                window_id=_bound_progress_context.window_id or _window_id,
                captured_at=int(datetime.utcnow().timestamp()),
                messages=list(_conversation_messages),
            ),
            rules=_bound_progress_context.rules,
        )

    # 未绑定上下文时，使用默认占位（便于最小演示）
    return ProgressEvaluationJobRequest(
        request_id=f"req_progress_{uuid4().hex[:10]}",
        journey_id="journey_unity_stage1",
        node=ProgressNode(
            node_id="n1",
            title="Related Work Section",
            description="将 related work 拆成可执行子任务，并完成关键资料整理",
            status="in_progress",
            assigned_role_id="role_researcher_01",
        ),
        role=ProgressRole(role_id="role_researcher_01", name="Researcher"),
        conversation_window=ConversationWindow(
            window_id=_window_id,
            captured_at=int(datetime.utcnow().timestamp()),
            messages=list(_conversation_messages),
        ),
        rules=ProgressRules(
            min_confidence_to_mark_progress=0.65,
            min_confidence_to_mark_completion=0.85,
            language="zh-CN",
        ),
    )


def _safe_iso_to_unix(timestamp_iso: str) -> int:
    try:
        if timestamp_iso.endswith("Z"):
            timestamp_iso = timestamp_iso[:-1] + "+00:00"
        return int(datetime.fromisoformat(timestamp_iso).timestamp())
    except Exception:
        return int(datetime.utcnow().timestamp())


@app.on_event("shutdown")
async def on_shutdown() -> None:
    await watcher.shutdown()
    await session_manager.shutdown()
