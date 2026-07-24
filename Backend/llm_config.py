from __future__ import annotations

import importlib
from dataclasses import dataclass


DEFAULT_API_BASE = "https://aihubmix.com/v1/chat/completions"
DEFAULT_MODEL = "gpt-4o-mini"
_PLACEHOLDER_VALUES = {
    "",
    "replace-with-your-api-key",
    "your-api-key",
    "你的key",
}


@dataclass(frozen=True)
class LlmConfig:
    api_key: str
    api_base: str
    model: str


def load_llm_config() -> LlmConfig:
    """Load local LLM settings from Backend/local_config.py."""
    try:
        local_config = importlib.import_module("local_config")
    except ModuleNotFoundError as exc:
        if exc.name != "local_config":
            raise
        raise RuntimeError(
            "Missing Backend/local_config.py. Copy local_config.example.py "
            "to local_config.py and set AIHUBMIX_API_KEY."
        ) from exc

    api_key = str(getattr(local_config, "AIHUBMIX_API_KEY", "")).strip()
    if api_key.lower() in _PLACEHOLDER_VALUES:
        raise RuntimeError(
            "AIHUBMIX_API_KEY is not configured in Backend/local_config.py."
        )

    api_base = str(
        getattr(local_config, "AIHUBMIX_API_BASE", DEFAULT_API_BASE)
    ).strip()
    model = str(getattr(local_config, "AIHUBMIX_MODEL", DEFAULT_MODEL)).strip()

    if not api_base:
        api_base = DEFAULT_API_BASE
    if not model:
        model = DEFAULT_MODEL

    return LlmConfig(api_key=api_key, api_base=api_base, model=model)
