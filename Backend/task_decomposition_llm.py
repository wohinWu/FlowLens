from __future__ import annotations

import json
import os
import urllib.error
import urllib.request
from typing import Any


class AIHubMixTaskDecomposer:
    def __init__(
        self,
        api_base: str = "https://aihubmix.com/v1/chat/completions",
        model: str = "gpt-4o-mini",
    ) -> None:
        self._api_base = api_base
        self._model = model
        # 本地开发可直接填 key；为空时会读取环境变量 AIHUBMIX_API_KEY。
        self._api_key_inline = "sk-2Gc2lOMNpMlsZ8sV9d2d05Ca211b451dBa3567D7A00256Dc"

    def generate(
        self,
        request_payload: dict[str, Any],
        min_count: int,
        max_count: int,
    ) -> list[dict[str, str]] | None:
        api_key = self._api_key_inline.strip() or os.getenv("AIHUBMIX_API_KEY", "").strip()
        if not api_key:
            return None

        strict_system_prompt = self._build_system_prompt(min_count=min_count, max_count=max_count)
        user_prompt = self._build_user_prompt(
            request_payload=request_payload,
            min_count=min_count,
            max_count=max_count,
        )

        content = self._request_chat_completion(
            api_key=api_key,
            messages=[
                {"role": "system", "content": strict_system_prompt},
                {"role": "user", "content": user_prompt},
            ],
        )
        if not content:
            return None

        parsed = self._parse_subtasks_json(content, min_count=min_count, max_count=max_count)
        if parsed:
            return parsed

        # 一次修复重试：把上次文本当作“待修复输入”，要求模型只输出合法 JSON。
        repair_prompt = (
            "请把下面文本修复为合法 JSON，且必须满足以下结构："
            '{"suggested_subtasks":[{"title":"...","description":"...","rationale":"..."}]}。'
            "不要输出解释，不要输出 markdown。"
            f"数量要求：{min_count}-{max_count}。"
            f"\n待修复文本：\n{content[:4000]}"
        )
        repaired = self._request_chat_completion(
            api_key=api_key,
            messages=[
                {"role": "system", "content": "你是 JSON 修复助手。"},
                {"role": "user", "content": repair_prompt},
            ],
        )
        if not repaired:
            return None
        return self._parse_subtasks_json(repaired, min_count=min_count, max_count=max_count)

    @staticmethod
    def _build_system_prompt(min_count: int, max_count: int) -> str:
        return (
            "你是任务拆分助手。\n"
            f"目标：将父任务拆分为 {min_count}-{max_count} 个子任务。\n"
            "硬性输出规则：\n"
            "1) 只输出 JSON；禁止 markdown、禁止解释性文字。\n"
            "2) JSON 顶层必须且仅包含字段 suggested_subtasks。\n"
            "3) suggested_subtasks 是数组，每个元素必须包含 title/description/rationale，且均为非空字符串。\n"
            "4) 子任务必须具体、可执行、互不重复。\n"
            "5) 语言使用中文。\n"
            "6) description 必须包含明确动作与可验收结果；禁止空泛描述。\n"
            "7) rationale 必须解释“为什么此步骤必要”，且要与本次用户输入强相关。\n"
            "8) 禁止复用通用套话，如“为后续写作提供基础”“有助于后续分类”等。\n"
            "输出模板：\n"
            '{"suggested_subtasks":[{"title":"...","description":"...","rationale":"..."}]}'
        )

    @staticmethod
    def _build_user_prompt(
        request_payload: dict[str, Any], min_count: int, max_count: int
    ) -> str:
        raw_desc = (
            request_payload.get("user_input", {}).get("raw_description", "")
            if isinstance(request_payload, dict)
            else ""
        )
        return (
            f"请根据以下输入进行任务拆分（数量 {min_count}-{max_count}）。\n"
            "额外要求：每个 description 和 rationale 至少包含一个来自 raw_description 的关键词。\n"
            f"raw_description：{raw_desc}\n"
            "输入 JSON：\n"
            f"{json.dumps(request_payload, ensure_ascii=False)}"
        )

    def _request_chat_completion(
        self,
        api_key: str,
        messages: list[dict[str, str]],
    ) -> str:
        body = {
            "model": self._model,
            "messages": messages,
            "temperature": 0.2,
        }

        req = urllib.request.Request(
            self._api_base,
            data=json.dumps(body, ensure_ascii=False).encode("utf-8"),
            headers={
                "Authorization": f"Bearer {api_key}",
                "Content-Type": "application/json",
            },
            method="POST",
        )

        try:
            with urllib.request.urlopen(req, timeout=35) as resp:
                raw = resp.read().decode("utf-8", errors="ignore")
        except (urllib.error.URLError, urllib.error.HTTPError, TimeoutError):
            return ""

        try:
            payload = json.loads(raw)
            return (
                payload.get("choices", [{}])[0]
                .get("message", {})
                .get("content", "")
                .strip()
            )
        except Exception:
            return ""

    @staticmethod
    def _parse_subtasks_json(
        content: str, min_count: int, max_count: int
    ) -> list[dict[str, str]] | None:
        text = (content or "").strip()
        if text.startswith("```"):
            text = text.replace("```json", "").replace("```", "").strip()

        try:
            data = json.loads(text)
        except Exception:
            return None

        items = data.get("suggested_subtasks")
        if not isinstance(items, list):
            return None

        cleaned: list[dict[str, str]] = []
        for idx, item in enumerate(items[:max_count], start=1):
            if not isinstance(item, dict):
                continue
            title = str(item.get("title", "")).strip()
            description = str(item.get("description", "")).strip()
            rationale = str(item.get("rationale", "")).strip()
            # 严格模式：任何字段缺失都视为无效，不做默认填充。
            if not title or not description or not rationale:
                continue
            cleaned.append(
                {
                    "title": title,
                    "description": description,
                    "rationale": rationale,
                }
            )

        if len(cleaned) < min_count:
            return None
        return cleaned
