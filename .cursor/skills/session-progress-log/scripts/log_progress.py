#!/usr/bin/env python3
"""Append one progress record to the FlowLens-style intermediate log.

Minimal test helper for the `session-progress-log` skill. Writes one JSON line
per call to `.flowlens/events.jsonl` at the repo root, matching the event schema
used by Backend/flowlens_watcher.py so the same watcher could consume it.

Usage:
    python scripts/log_progress.py --text "本轮做了什么" \
        --kind progress --files path/a.cs path/b.md --next "下一步"
"""
from __future__ import annotations

import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

VALID_KINDS = {"progress", "change", "blocked", "done", "note"}


def repo_root() -> Path:
    # scripts/ -> session-progress-log/ -> skills/ -> .cursor/ -> repo root
    return Path(__file__).resolve().parents[4]


def main() -> int:
    parser = argparse.ArgumentParser(description="Append a progress record.")
    parser.add_argument("--text", required=True, help="一句话进展摘要（中文）")
    parser.add_argument("--kind", default="progress", choices=sorted(VALID_KINDS))
    parser.add_argument("--files", nargs="*", default=[], help="本轮涉及的文件路径")
    parser.add_argument("--next", dest="next_step", default="", help="下一步（可选）")
    args = parser.parse_args()

    flowlens_dir = repo_root() / ".flowlens"
    flowlens_dir.mkdir(parents=True, exist_ok=True)
    events_path = flowlens_dir / "events.jsonl"

    record = {
        "ts": int(datetime.now(timezone.utc).timestamp()),
        "time_local": datetime.now().astimezone().isoformat(timespec="seconds"),
        "role": "assistant",
        "kind": args.kind,
        "text": args.text,
    }
    if args.files:
        record["files"] = args.files
    if args.next_step:
        record["next"] = args.next_step

    with events_path.open("a", encoding="utf-8") as f:
        f.write(json.dumps(record, ensure_ascii=False) + "\n")

    print(f"logged -> {events_path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
