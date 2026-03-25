from __future__ import annotations

import asyncio
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Awaitable, Callable

from playwright.async_api import BrowserContext, Page, Playwright, async_playwright

MessagePusher = Callable[[dict[str, Any]], Awaitable[None]]


class ChatGPTSessionManager:
    def __init__(self, user_data_dir: str = "./playwright_profile") -> None:
        self._user_data_dir = str(Path(user_data_dir).resolve())
        self._playwright: Playwright | None = None
        self._context: BrowserContext | None = None
        self._page: Page | None = None
        self._poll_task: asyncio.Task | None = None

        self._last_user_count = 0
        self._last_assistant_count = 0
        self._lock = asyncio.Lock()

    async def start_session(self, url: str, push_message: MessagePusher) -> dict[str, Any]:
        async with self._lock:
            await self._ensure_context()
            await self._stop_polling()
            await self._close_current_page()

            assert self._context is not None
            self._page = await self._context.new_page()
            try:
                await self._page.goto(url, wait_until="domcontentloaded", timeout=60_000)
            except Exception:
                # 未登录或页面加载失败都不应导致服务崩溃，后续轮询继续尝试读取。
                pass

            self._last_user_count = 0
            self._last_assistant_count = 0
            self._poll_task = asyncio.create_task(self._poll_loop(push_message))

            return {"status": "started", "url": url}

    async def shutdown(self) -> None:
        async with self._lock:
            await self._stop_polling()
            await self._close_current_page()
            await self._close_context()

    async def _ensure_context(self) -> None:
        if self._context is not None:
            return

        Path(self._user_data_dir).mkdir(parents=True, exist_ok=True)
        self._playwright = await async_playwright().start()
        self._context = await self._playwright.chromium.launch_persistent_context(
            user_data_dir=self._user_data_dir,
            headless=False,
        )

    async def _poll_loop(self, push_message: MessagePusher) -> None:
        while True:
            await asyncio.sleep(1.0)
            page = self._page
            if page is None or page.is_closed():
                return

            user_texts = await self._collect_texts(page, '[data-message-author-role="user"]')
            assistant_texts = await self._collect_texts(page, '[data-message-author-role="assistant"]')

            if len(user_texts) > self._last_user_count:
                for text in user_texts[self._last_user_count :]:
                    await push_message(self._to_payload("user_message", text))
                self._last_user_count = len(user_texts)

            if len(assistant_texts) > self._last_assistant_count:
                for text in assistant_texts[self._last_assistant_count :]:
                    await push_message(self._to_payload("assistant_message", text))
                self._last_assistant_count = len(assistant_texts)

    async def _collect_texts(self, page: Page, selector: str) -> list[str]:
        try:
            locator = page.locator(selector)
            count = await locator.count()
            values: list[str] = []
            for i in range(count):
                try:
                    text = (await locator.nth(i).inner_text()).strip()
                except Exception:
                    continue
                if text:
                    values.append(text)
            return values
        except Exception:
            return []

    @staticmethod
    def _to_payload(msg_type: str, text: str) -> dict[str, str]:
        return {
            "type": msg_type,
            "text": text,
            "timestamp": datetime.now(timezone.utc).isoformat(),
        }

    async def _stop_polling(self) -> None:
        if self._poll_task is None:
            return
        self._poll_task.cancel()
        try:
            await self._poll_task
        except asyncio.CancelledError:
            pass
        finally:
            self._poll_task = None

    async def _close_current_page(self) -> None:
        if self._page is None:
            return
        try:
            if not self._page.is_closed():
                await self._page.close()
        except Exception:
            pass
        finally:
            self._page = None

    async def _close_context(self) -> None:
        if self._context is not None:
            try:
                await self._context.close()
            except Exception:
                pass
            finally:
                self._context = None

        if self._playwright is not None:
            try:
                await self._playwright.stop()
            except Exception:
                pass
            finally:
                self._playwright = None
