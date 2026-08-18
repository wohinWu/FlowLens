"""FlowLens desktop entry point.

The packaged app serves the existing FastAPI/React application on an ephemeral
loopback port and displays it in a native pywebview window.
"""

from __future__ import annotations

import logging
import multiprocessing
import os
import socket
import sys
import threading
import time
import urllib.request
from pathlib import Path
from typing import Any


APP_NAME = "FlowLens"


def _log_path() -> Path:
    if sys.platform == "win32":
        base = Path(os.environ.get("LOCALAPPDATA", Path.home()))
    elif sys.platform == "darwin":
        base = Path.home() / "Library" / "Logs"
    else:
        base = Path(os.environ.get("XDG_STATE_HOME", Path.home() / ".local/state"))
    folder = base / APP_NAME
    folder.mkdir(parents=True, exist_ok=True)
    return folder / "flowlens.log"


def _configure_logging() -> None:
    logging.basicConfig(
        filename=_log_path(),
        level=logging.INFO,
        format="%(asctime)s %(levelname)s %(name)s: %(message)s",
        encoding="utf-8",
    )


def _free_loopback_port() -> int:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as sock:
        sock.bind(("127.0.0.1", 0))
        return int(sock.getsockname()[1])


def _wait_until_ready(url: str, timeout: float = 15.0) -> None:
    deadline = time.monotonic() + timeout
    last_error: Exception | None = None
    while time.monotonic() < deadline:
        try:
            with urllib.request.urlopen(f"{url}/api/health", timeout=0.5) as response:
                if response.status == 200:
                    return
        except Exception as error:  # server startup is intentionally polled
            last_error = error
            time.sleep(0.1)
    raise RuntimeError("FlowLens 本机服务启动超时。") from last_error


def _show_fatal_error(message: str) -> None:
    logging.exception(message)
    try:
        import tkinter as tk
        from tkinter import messagebox

        root = tk.Tk()
        root.withdraw()
        messagebox.showerror(APP_NAME, f"{message}\n\n日志：{_log_path()}", parent=root)
        root.destroy()
    except Exception:
        pass


def main() -> int:
    _configure_logging()
    server: Any | None = None
    server_thread: threading.Thread | None = None
    try:
        # Import after logging is configured. Importing also mounts bundled dist/.
        import uvicorn
        import webview

        from server.main import app

        port = _free_loopback_port()
        url = f"http://127.0.0.1:{port}"
        config = uvicorn.Config(
            app,
            host="127.0.0.1",
            port=port,
            log_level="warning",
            access_log=False,
        )
        server = uvicorn.Server(config)
        server_thread = threading.Thread(
            target=server.run,
            name="flowlens-server",
            daemon=True,
        )
        server_thread.start()
        _wait_until_ready(url)

        webview.create_window(
            APP_NAME,
            url=url,
            width=1440,
            height=920,
            min_size=(1024, 680),
            background_color="#F5E8C8",
        )
        webview.start(debug=os.environ.get("FLOWLENS_DESKTOP_DEBUG") == "1")
        return 0
    except Exception as error:
        _show_fatal_error(f"FlowLens 无法启动：{error}")
        return 1
    finally:
        if server is not None:
            server.should_exit = True
        if server_thread is not None and server_thread.is_alive():
            server_thread.join(timeout=5)


if __name__ == "__main__":
    multiprocessing.freeze_support()
    raise SystemExit(main())
