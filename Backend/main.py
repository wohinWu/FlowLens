from __future__ import annotations

import json

from fastapi import FastAPI, Request, WebSocket, WebSocketDisconnect

from chatgpt_session import ChatGPTSessionManager
from schemas import StartSessionRequest
from ws_hub import WebSocketHub

app = FastAPI(title="Agent Event Test Service")
ws_hub = WebSocketHub()
session_manager = ChatGPTSessionManager(user_data_dir="./playwright_profile")


@app.get("/health")
async def health() -> dict:
    return {"status": "ok"}


@app.post("/start-session")
async def start_session(request: StartSessionRequest) -> dict:
    return await session_manager.start_session(str(request.url), ws_hub.broadcast)


@app.websocket("/ws")
async def websocket_endpoint(websocket: WebSocket) -> None:
    await ws_hub.connect(websocket)
    try:
        while True:
            # 最小实现只需要保持连接，不依赖客户端主动消息。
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

    # 为了验证 Unity -> Python -> Unity 链路，固定回一条可被 ApplyAgentEvent 处理的事件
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


@app.on_event("shutdown")
async def on_shutdown() -> None:
    await session_manager.shutdown()