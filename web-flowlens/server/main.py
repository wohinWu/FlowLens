from __future__ import annotations

import asyncio
import re
from contextlib import asynccontextmanager
from pathlib import Path
from uuid import uuid4

from fastapi import FastAPI, HTTPException, WebSocket, WebSocketDisconnect
from fastapi.middleware.cors import CORSMiddleware
from fastapi.middleware.trustedhost import TrustedHostMiddleware
from fastapi.responses import JSONResponse
from fastapi.staticfiles import StaticFiles

from .bootstrap import bootstrap_workspace
from .folder_picker import FolderPickerUnavailable, open_folder_picker
from .protocol import (
    generate_thread_protocol_files,
    now_ts,
    read_thread_bootstrap_result,
)
from .schemas import (
    FlowLensThreadBootstrapResultRequest,
    FlowLensThreadRegisterRequest,
    FlowLensThreadRequest,
    FlowLensThreadUnregisterRequest,
    ManualSightingRequest,
    ObservationReportPayload,
    ReportEvidence,
    WorkspaceBootstrapRequest,
)
from .watcher import FlowLensWatcher
from .ws_hub import WebSocketHub

ROOT_DIR = Path(__file__).resolve().parents[1]
DIST_DIR = ROOT_DIR / "dist"
ws_hub = WebSocketHub()
watcher = FlowLensWatcher(ws_hub.broadcast)


@asynccontextmanager
async def lifespan(_: FastAPI):
    yield
    await watcher.shutdown()


app = FastAPI(
    title="FlowLens Web Service",
    version="0.3.0",
    docs_url="/api/docs",
    openapi_url="/api/openapi.json",
    lifespan=lifespan,
)
app.add_middleware(
    TrustedHostMiddleware,
    allowed_hosts=["127.0.0.1", "localhost", "testserver"],
)
app.add_middleware(
    CORSMiddleware,
    allow_origin_regex=r"https?://(127\.0\.0\.1|localhost)(:\d+)?",
    allow_credentials=False,
    allow_methods=["GET", "POST"],
    allow_headers=["Content-Type", "X-FlowLens-Client"],
)


@app.get("/api/health")
async def health() -> dict[str, int | str]:
    return {
        "status": "ok",
        "service": "flowlens-web",
        "watchers": watcher.watch_count,
        "websocket_clients": ws_hub.client_count,
    }


@app.post("/api/system/select-folder")
async def select_folder() -> dict[str, str]:
    """为本地桌面原型打开系统文件夹选择器；不可用时前端仍可手输路径。"""
    try:
        folder_path = await asyncio.to_thread(open_folder_picker)
    except FolderPickerUnavailable as error:
        raise HTTPException(status_code=503, detail=str(error)) from error
    return {"folder_path": folder_path}


@app.post("/api/workspace/bootstrap")
async def bootstrap_flowlens_workspace(
    request: WorkspaceBootstrapRequest,
) -> dict:
    try:
        return bootstrap_workspace(request.folder_path)
    except ValueError as error:
        raise HTTPException(status_code=400, detail=str(error)) from error


@app.post("/api/agent/flowlens/thread")
async def create_flowlens_thread(request: FlowLensThreadRequest) -> dict:
    """Install/update a namespaced v4 Work Thread protocol for one AI conversation."""
    try:
        result = generate_thread_protocol_files(
            folder_path=request.folder_path,
            journey_id=request.journey_id,
            journey_title=request.journey_title,
            thread_id=request.thread_id,
            thread_title=request.thread_title,
            agent_name=request.agent_name,
            context_summary=request.context_summary,
            context_sources=request.context_sources,
            binding_mode=request.binding_mode,
            conversation_ref=request.conversation_ref,
            focuses=[focus.model_dump() for focus in request.focuses],
            bootstrap_mode=request.bootstrap_mode,
        )
        return result
    except ValueError as error:
        raise HTTPException(status_code=400, detail=str(error)) from error
    except PermissionError as error:
        raise HTTPException(
            status_code=403,
            detail="没有权限在该工作文件夹中创建线程级 .flowlens 协议。",
        ) from error
    except OSError as error:
        raise HTTPException(
            status_code=500,
            detail=f"无法写入线程级 .flowlens 协议：{error}",
        ) from error


@app.post("/api/agent/flowlens/thread/register")
async def register_flowlens_thread(
    request: FlowLensThreadRegisterRequest,
) -> dict:
    try:
        return await watcher.register_thread(
            workspace_id=request.journey_id,
            thread_id=request.thread_id,
            folder_path=request.folder_path,
            poll_interval=request.poll_interval_sec,
        )
    except ValueError as error:
        raise HTTPException(status_code=400, detail=str(error)) from error


@app.post("/api/agent/flowlens/thread/unregister")
async def unregister_flowlens_thread(
    request: FlowLensThreadUnregisterRequest,
) -> dict:
    try:
        return await watcher.unregister_thread(
            workspace_id=request.journey_id,
            thread_id=request.thread_id,
        )
    except ValueError as error:
        raise HTTPException(status_code=400, detail=str(error)) from error


@app.post("/api/agent/flowlens/thread/bootstrap-result")
async def get_flowlens_thread_bootstrap_result(
    request: FlowLensThreadBootstrapResultRequest,
) -> dict:
    try:
        return read_thread_bootstrap_result(
            folder_path=request.folder_path,
            journey_id=request.journey_id,
            thread_id=request.thread_id,
        )
    except ValueError as error:
        raise HTTPException(status_code=400, detail=str(error)) from error


@app.post(
    "/api/agent/manual-sighting",
    response_model=ObservationReportPayload,
)
async def manual_sighting(
    request: ManualSightingRequest,
) -> ObservationReportPayload:
    report = build_manual_report(request)
    await ws_hub.broadcast(
        {"type": "observation_report", "report": report.model_dump()},
    )
    return report


SIGNAL_LABELS = {
    "阶段进展": "pending_verification",
    "阶段性进展": "pending_verification",
    "可能完成": "candidate_complete",
    "工作受阻": "blocked",
    "遇到阻塞": "blocked",
    "方向变化": "drifted",
    "方向偏移": "drifted",
    "产生新分支": "branched",
}
SIGNAL_TITLES = {
    "candidate_complete": "这个观察点可能已经完成",
    "pending_verification": "这个观察点有新的进展值得查看",
    "blocked": "这个观察点可能需要帮助才能继续",
    "drifted": "这个观察点的工作方向出现了变化",
    "branched": "这个观察点出现了新的工作分支",
}


def build_manual_report(
    request: ManualSightingRequest,
) -> ObservationReportPayload:
    raw_summary = request.summary_text.strip()
    match = re.match(r"^\[(?:观察线索类型|信号类型)：([^\]]+)\]\s*", raw_summary)
    explicit_label = match.group(1).strip() if match else ""
    summary = raw_summary[match.end() :].strip() if match else raw_summary
    report_type = SIGNAL_LABELS.get(explicit_label)
    confidence = 0.65 if report_type else 0.55
    rule = "manual_signal_selection" if report_type else "manual_sighting"

    if report_type is None:
        lowered = summary.lower()
        if any(word in lowered for word in ("阻塞", "卡住", "blocked", "failed")):
            report_type = "blocked"
        elif any(word in lowered for word in ("偏移", "偏离", "drift")):
            report_type = "drifted"
        elif any(word in lowered for word in ("新分支", "另一条路线", "branch")):
            report_type = "branched"
        elif any(
            word in lowered
            for word in ("已完成", "完成了", "通过验证", "done", "completed")
        ):
            report_type = "candidate_complete"
        else:
            report_type = "pending_verification"

    return ObservationReportPayload(
        report_id=f"rep_{uuid4().hex[:12]}",
        workspace_id=request.workspace_id,
        node_id=request.node_id,
        report_type=report_type,  # type: ignore[arg-type]
        title=SIGNAL_TITLES[report_type],
        summary=summary[:1200],
        possible_status=report_type,  # type: ignore[arg-type]
        evidence=ReportEvidence(
            source_label="手动记录",
            quote=summary[:180],
            rule=rule,
            confidence=confidence,
        ),
        suggested_actions=["现在查看", "稍后提醒", "忽略这条线索"],
        created_at=now_ts(),
    )


@app.websocket("/socket")
@app.websocket("/ws")
async def websocket_endpoint(websocket: WebSocket) -> None:
    await ws_hub.connect(websocket)
    try:
        while True:
            message = await websocket.receive_text()
            if message == "ping":
                await websocket.send_json({"type": "pong", "at": now_ts()})
    except WebSocketDisconnect:
        pass
    finally:
        await ws_hub.disconnect(websocket)


if DIST_DIR.is_dir() and (DIST_DIR / "index.html").is_file():
    app.mount("/", StaticFiles(directory=DIST_DIR, html=True), name="web")
else:

    @app.get("/")
    async def development_root() -> JSONResponse:
        return JSONResponse(
            {
                "service": "flowlens-web",
                "status": "backend-only",
                "message": "运行 npm run dev，或先运行 npm run build 后再执行 npm start。",
            },
        )
