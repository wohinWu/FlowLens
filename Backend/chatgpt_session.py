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
        self._last_generic_count = 0
        self._lock = asyncio.Lock()

    async def start_session(self, url: str, push_message: MessagePusher) -> dict[str, Any]:
        async with self._lock:
            await self._ensure_context()
            await self._stop_polling()

            assert self._context is not None
            # 每次绑定都新开一个标签页，避免后绑定 URL 覆盖前一个任务的页面。
            # 当前轮询仍聚焦最新标签页；后续可按 window_id 扩展多页并行监听。
            self._page = await self._context.new_page()
            try:
                await self._page.goto(url, wait_until="domcontentloaded", timeout=60_000)
            except Exception:
                # 未登录或页面加载失败都不应导致服务崩溃，后续轮询继续尝试读取。
                pass

            self._last_user_count = 0
            self._last_assistant_count = 0
            self._last_generic_count = 0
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

            # 多平台兼容：按 role 走候选选择器聚合，支持 ChatGPT / Kimi / 通用聊天页面。
            user_texts = await self._collect_role_texts(page, "user")
            assistant_texts = await self._collect_role_texts(page, "assistant")

            if len(user_texts) > self._last_user_count:
                for text in user_texts[self._last_user_count :]:
                    await push_message(self._to_payload("user_message", text))
                self._last_user_count = len(user_texts)

            if len(assistant_texts) > self._last_assistant_count:
                for text in assistant_texts[self._last_assistant_count :]:
                    await push_message(self._to_payload("assistant_message", text))
                self._last_assistant_count = len(assistant_texts)

            # Kimi/其他站点兜底：若标准 role 选择器抓不到 assistant，
            # 则退化为通用消息块抓取，先保证“有内容可回传”。
            if len(assistant_texts) == 0:
                generic_texts = await self._collect_generic_texts(page)
                if len(generic_texts) > self._last_generic_count:
                    for text in generic_texts[self._last_generic_count :]:
                        await push_message(self._to_payload("assistant_message", text))
                self._last_generic_count = len(generic_texts)

    async def _collect_role_texts(self, page: Page, role: str) -> list[str]:
        selectors = self._selectors_for_role(role)
        merged: list[str] = []
        seen: set[str] = set()

        for selector in selectors:
            values = await self._collect_texts(page, selector)
            for text in values:
                normalized = self._normalize_text(text)
                if not normalized or normalized in seen:
                    continue
                seen.add(normalized)
                merged.append(normalized)

        # 兜底：如果常见选择器都没抓到，再尝试一组通用 class 规则（对 Kimi/新版本页面更稳）。
        if not merged:
            fallback_values = await self._collect_texts(page, self._fallback_selector_for_role(role))
            for text in fallback_values:
                normalized = self._normalize_text(text)
                if not normalized or normalized in seen:
                    continue
                seen.add(normalized)
                merged.append(normalized)

        return merged

    @staticmethod
    def _selectors_for_role(role: str) -> list[str]:
        if role == "user":
            return [
                '[data-message-author-role="user"]',          # ChatGPT
                '[data-role="user"]',                          # 部分实现
                '[data-author-role="user"]',                   # 部分实现
                '[data-testid*="user"]',
                '[data-testid*="human"]',
                ".message.user",
                ".message-item.user",
                ".chat-message.user",
                ".msg.user",
                ".bubble.user",
                "article.user",
                ".user-message",
            ]
        return [
            '[data-message-author-role="assistant"]',          # ChatGPT
            '[data-role="assistant"]',
            '[data-author-role="assistant"]',
            '[data-testid*="assistant"]',
            '[data-testid*="ai"]',
            '[data-testid*="bot"]',
            ".message.assistant",
            ".message-item.assistant",
            ".chat-message.assistant",
            ".msg.assistant",
            ".bubble.assistant",
            ".message.ai",
            ".message-item.ai",
            ".chat-message.ai",
            ".msg.ai",
            ".bubble.ai",
            "article.assistant",
            ".assistant-message",
            ".ai-message",
            ".bot-message",
            ".markdown-body",
            ".markdown.prose",
        ]

    @staticmethod
    def _fallback_selector_for_role(role: str) -> str:
        if role == "user":
            return (
                '[class*="user-message"], [class*="user_msg"], [class*="user-bubble"], '
                '[class*="from-user"], [class*="human-message"], [class*="question"]'
            )
        return (
            '[class*="assistant-message"], [class*="assistant_msg"], [class*="ai-message"], '
            '[class*="from-assistant"], [class*="bot-message"], [class*="model-message"], '
            '[class*="answer"], [class*="response"]'
        )

    @staticmethod
    def _normalize_text(text: str) -> str:
        return " ".join((text or "").split()).strip()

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

    async def _collect_generic_texts(self, page: Page) -> list[str]:
        selectors = [
            ".markdown",
            ".markdown-body",
            ".prose",
            "[data-testid*='message']",
            "[class*='message-content']",
            "[class*='chat-message']",
            "[class*='assistant'] .markdown",
            "[class*='answer']",
        ]

        merged: list[str] = []
        seen: set[str] = set()
        for selector in selectors:
            values = await self._collect_texts(page, selector)
            for text in values:
                normalized = self._normalize_text(text)
                # 过滤过短文本，降低把按钮/菜单误判成消息的概率。
                if len(normalized) < 12:
                    continue
                if normalized in seen:
                    continue
                seen.add(normalized)
                merged.append(normalized)
        return merged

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
