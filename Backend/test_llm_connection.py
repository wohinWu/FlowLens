from __future__ import annotations

import json
import sys
import urllib.error
import urllib.request

from llm_config import load_llm_config


def _mask_key(api_key: str) -> str:
    if len(api_key) <= 8:
        return "*" * len(api_key)
    return f"{api_key[:4]}...{api_key[-4:]}"


def main() -> int:
    try:
        config = load_llm_config()
    except RuntimeError as exc:
        print(f"[CONFIG ERROR] {exc}")
        return 1

    print(f"Endpoint: {config.api_base}")
    print(f"Model:    {config.model}")
    print(f"API key:  {_mask_key(config.api_key)}")
    print("Sending a minimal chat completion request...")

    payload = {
        "model": config.model,
        "messages": [
            {
                "role": "user",
                "content": "Reply with exactly: FlowLens API OK",
            }
        ],
        "temperature": 0,
        "max_tokens": 20,
    }
    request = urllib.request.Request(
        config.api_base,
        data=json.dumps(payload).encode("utf-8"),
        headers={
            "Authorization": f"Bearer {config.api_key}",
            "Content-Type": "application/json",
            "Accept": "application/json",
        },
        method="POST",
    )

    try:
        with urllib.request.urlopen(request, timeout=35) as response:
            body = response.read().decode("utf-8", errors="replace")
            status = response.status
    except urllib.error.HTTPError as exc:
        body = exc.read().decode("utf-8", errors="replace")
        print(f"[HTTP ERROR] status={exc.code}")
        print(body[:2000])
        return 2
    except urllib.error.URLError as exc:
        print(f"[NETWORK ERROR] {exc.reason}")
        return 3
    except TimeoutError:
        print("[TIMEOUT] No response within 35 seconds.")
        return 4

    try:
        result = json.loads(body)
        content = (
            result.get("choices", [{}])[0]
            .get("message", {})
            .get("content", "")
            .strip()
        )
    except (json.JSONDecodeError, AttributeError, IndexError) as exc:
        print(f"[INVALID RESPONSE] HTTP {status}: {exc}")
        print(body[:2000])
        return 5

    if not content:
        print(f"[INVALID RESPONSE] HTTP {status}: missing choices[0].message.content")
        print(body[:2000])
        return 5

    print(f"[SUCCESS] HTTP {status}")
    print(f"Model reply: {content}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
