from __future__ import annotations

import json
import os
import urllib.error
import urllib.request
from typing import Any


class AIHubMixProgressEvaluator:
    def __init__(
        self,
        api_base: str = "https://aihubmix.com/v1/chat/completions",
        model: str = "gpt-4o-mini",
    ) -> None:
        self._api_base = api_base
        self._model = model
        # 本地可直接填；为空时从环境变量读取。
        self._api_key_inline = "sk-2Gc2lOMNpMlsZ8sV9d2d05Ca211b451dBa3567D7A00256Dc"

    def evaluate(self, request_payload: dict[str, Any]) -> dict[str, Any] | None:
        api_key = self._api_key_inline.strip() or os.getenv("AIHUBMIX_API_KEY", "").strip()
        if not api_key:
            return None

        messages = [
            {"role": "system", "content": self._build_system_prompt()},
            {"role": "user", "content": self._build_user_prompt(request_payload)},
        ]
        content = self._request_chat_completion(api_key=api_key, messages=messages)
        if not content:
            return None

        parsed = self._parse_result_json(content)
        if parsed:
            return parsed

        repair_prompt = (
            "请把下面文本修复为合法 JSON，字段必须完整且类型正确。"
            "禁止解释，禁止 markdown。\n"
            f"待修复文本：\n{content[:4000]}"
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
        return self._parse_result_json(repaired)

    @staticmethod
    def _build_system_prompt() -> str:
        return (
            "你是进展判定助手。根据 node 目标与 conversation_window.messages 判断任务进展。\n"
            "严格输出 JSON，不要 markdown，不要解释。\n"
            "必须输出字段：\n"
            "{"
            '"node_id":"...",'
            '"progress_detected":true|false,'
            '"completion_detected":true|false,'
            '"progress_kind":"none|weak|substantial",'
            '"confidence":0.0-1.0,'
            '"evidence":{"source_role_id":"...","quote":"...","rule":"...","confidence":0.0-1.0},'
            '"summary":"...",'
            '"suggested_actions":["..."]'
            "}\n"
            "规则：\n"
            "1) progress_detected 依据 assistant 回复是否对 node.title/node.description 有实质推进。\n"
            "2) completion_detected 只有在 assistant 给出可验收结果时才可为 true。\n"
            "3) confidence 与 evidence.confidence 必须一致。\n"
            "4) summary 用中文。\n"
            "5) suggested_actions 至少一个。"
        )

    @staticmethod
    def _build_user_prompt(request_payload: dict[str, Any]) -> str:
        return (
            "请对以下请求做进展判定，输出严格 JSON：\n"
            f"{json.dumps(request_payload, ensure_ascii=False)}"
        )

    def _request_chat_completion(
        self, api_key: str, messages: list[dict[str, str]]
    ) -> str:
        body = {
            "model": self._model,
            "messages": messages,
            "temperature": 0.1,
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
    def _parse_result_json(content: str) -> dict[str, Any] | None:
        text = (content or "").strip()
        if text.startswith("```"):
            text = text.replace("```json", "").replace("```", "").strip()
        try:
            data = json.loads(text)
        except Exception:
            return None

        required = [
            "node_id",
            "progress_detected",
            "completion_detected",
            "progress_kind",
            "confidence",
            "evidence",
            "summary",
            "suggested_actions",
        ]
        if any(k not in data for k in required):
            return None

        if data.get("progress_kind") not in {"none", "weak", "substantial"}:
            return None

        if not isinstance(data.get("progress_detected"), bool):
            return None
        if not isinstance(data.get("completion_detected"), bool):
            return None
        if not isinstance(data.get("confidence"), (int, float)):
            return None

        evidence = data.get("evidence")
        if not isinstance(evidence, dict):
            return None
        for key in ["source_role_id", "quote", "rule", "confidence"]:
            if key not in evidence:
                return None
        if not isinstance(evidence.get("confidence"), (int, float)):
            return None

        if not isinstance(data.get("summary"), str) or not data.get("summary").strip():
            return None
        if not isinstance(data.get("suggested_actions"), list) or len(data.get("suggested_actions")) == 0:
            return None

        # 规范数值区间
        conf = float(data["confidence"])
        evidence_conf = float(evidence["confidence"])
        data["confidence"] = max(0.0, min(1.0, conf))
        evidence["confidence"] = max(0.0, min(1.0, evidence_conf))
        return data
