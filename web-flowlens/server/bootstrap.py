"""从用户授权的工作文件夹生成低侵入的初始观察地图。"""

from __future__ import annotations

import json
import re
from pathlib import Path
from typing import Any

from .protocol import resolve_authorized_folder

MAX_DOCUMENT_CHARS = 12_000
MAX_CONTEXT_DOCUMENTS = 6
CONTEXT_FILENAMES = {
    "readme.md",
    "readme.txt",
    "agents.md",
    "todo.md",
    "tasks.md",
    "plan.md",
    "roadmap.md",
    "journey.md",
}
MANIFEST_FILENAMES = {
    "package.json",
    "pyproject.toml",
    "cargo.toml",
    "go.mod",
    "requirements.txt",
    "pom.xml",
    "build.gradle",
    "composer.json",
}
IGNORED_NAMES = {
    ".git",
    ".idea",
    ".vscode",
    "node_modules",
    "dist",
    "build",
    "target",
    "__pycache__",
}


def _safe_read(path: Path, limit: int = MAX_DOCUMENT_CHARS) -> str:
    try:
        return path.read_text(encoding="utf-8-sig", errors="replace")[:limit]
    except OSError:
        return ""


def _relative(path: Path, base: Path) -> str:
    try:
        return path.relative_to(base).as_posix()
    except ValueError:
        return path.name


def _top_level_entries(base: Path) -> list[str]:
    try:
        entries = [
            path.name
            for path in base.iterdir()
            if path.name.lower() not in IGNORED_NAMES
        ]
    except OSError:
        return []
    return sorted(entries, key=str.lower)[:60]


def _context_documents(base: Path) -> list[Path]:
    candidates: list[Path] = []
    try:
        for path in base.iterdir():
            if not path.is_file():
                continue
            lowered = path.name.lower()
            if lowered in CONTEXT_FILENAMES or lowered in MANIFEST_FILENAMES:
                candidates.append(path)
    except OSError:
        return []

    priority = {name: index for index, name in enumerate(CONTEXT_FILENAMES)}
    return sorted(
        candidates,
        key=lambda path: (
            priority.get(path.name.lower(), len(priority) + 1),
            path.name.lower(),
        ),
    )[:MAX_CONTEXT_DOCUMENTS]


def _git_branch(base: Path) -> str | None:
    git_path = base / ".git"
    if git_path.is_file():
        raw = _safe_read(git_path, 1000).strip()
        match = re.match(r"gitdir:\s*(.+)", raw, flags=re.IGNORECASE)
        if not match:
            return None
        git_path = (base / match.group(1).strip()).resolve()
    head = _safe_read(git_path / "HEAD", 1000).strip()
    if head.startswith("ref: refs/heads/"):
        return head.removeprefix("ref: refs/heads/")
    return head[:12] if head else None


def _detect_agent(base: Path, documents: list[Path]) -> str:
    names = {path.name.lower() for path in documents}
    if (base / ".cursor").exists():
        return "Cursor"
    if (base / ".claude").exists() or "claude.md" in names:
        return "Claude Code"
    if (base / ".codex").exists() or "agents.md" in names:
        return "OpenAI Codex"
    return "OpenAI Codex"


def _project_type(entries: list[str]) -> str:
    lowered = {name.lower() for name in entries}
    if "package.json" in lowered:
        return "JavaScript / TypeScript 项目"
    if "pyproject.toml" in lowered or "requirements.txt" in lowered:
        return "Python 项目"
    if "cargo.toml" in lowered:
        return "Rust 项目"
    if "go.mod" in lowered:
        return "Go 项目"
    if any(name.endswith(".unity") for name in lowered) or "assets" in lowered:
        return "创作或应用项目"
    return "通用工作项目"


def _extract_title(base: Path, documents: list[tuple[Path, str]]) -> str:
    for path, content in documents:
        if path.name.lower() == "package.json":
            try:
                package = json.loads(content)
                name = str(package.get("name", "")).strip()
                if name:
                    return name
            except (json.JSONDecodeError, TypeError):
                pass
        heading = re.search(r"^#\s+(.+?)\s*$", content, flags=re.MULTILINE)
        if heading:
            return heading.group(1).strip()[:120]
    return base.name


def _clean_task(text: str) -> str:
    value = re.sub(r"[`*_#]", "", text).strip()
    value = re.sub(r"\s+", " ", value)
    return value[:100]


def _attention_drafts(
    title: str,
    project_type: str,
    branch: str | None,
    documents: list[tuple[Path, str]],
) -> list[dict[str, Any]]:
    tasks: list[tuple[str, str]] = []
    for path, content in documents:
        for match in re.finditer(r"^\s*[-*]\s*\[\s\]\s+(.+?)\s*$", content, re.MULTILINE):
            task = _clean_task(match.group(1))
            if task and all(existing[0] != task for existing in tasks):
                tasks.append((task, path.name))
            if len(tasks) >= 4:
                break
        if len(tasks) >= 4:
            break

    if tasks:
        return [
            {
                "title": task,
                "description": f"从 {source} 中发现的开放事项。它是可修改的初步观察点，不是预先承诺的完成标准。",
                "rationale": f"来自 {source} 的未完成条目",
                "attention_kind": "focus",
                "source": source,
                "confidence": 0.82,
            }
            for task, source in tasks
        ]

    branch_copy = f"当前 Git 分支为 {branch}。" if branch else "尚未发现明确的 Git 分支信息。"
    return [
        {
            "title": "当前观察点",
            "description": f"围绕“{title}”正在形成的主要工作。FlowLens 会根据后续 AI Agent 活动继续调整这个观察点。",
            "rationale": f"依据文件夹概要识别为{project_type}",
            "attention_kind": "focus",
            "source": "workspace_overview",
            "confidence": 0.62,
        },
        {
            "title": "近期变化与活跃分支",
            "description": f"留意正在发生的实现变化、新方向和需要单独跟踪的支线。{branch_copy}",
            "rationale": "从项目结构和 Git 概要建立动态观察入口",
            "attention_kind": "branch",
            "source": "git_metadata",
            "confidence": 0.56,
        },
        {
            "title": "等待决定与潜在阻塞",
            "description": "收集 AI 等待输入、方向不清或工作受阻的时刻，只在需要人介入时提醒。",
            "rationale": "为注意力切换保留低打扰入口",
            "attention_kind": "decision",
            "source": "flowlens_default",
            "confidence": 0.48,
        },
    ]


def bootstrap_workspace(folder_path: str) -> dict[str, Any]:
    base = resolve_authorized_folder(folder_path)
    entries = _top_level_entries(base)
    paths = _context_documents(base)
    documents = [(path, _safe_read(path)) for path in paths]
    branch = _git_branch(base)
    project_type = _project_type(entries)
    title = _extract_title(base, documents)
    sources = [_relative(path, base) for path in paths]
    if branch:
        sources.append(".git/HEAD")

    summary_parts = [f"识别为{project_type}"]
    if branch:
        summary_parts.append(f"当前分支 {branch}")
    if sources:
        summary_parts.append(f"参考 {len(sources)} 个概要来源")

    return {
        "folder_path": str(base),
        "title": title,
        "context_summary": "；".join(summary_parts) + "。",
        "context_sources": sources,
        "top_level_entries": entries,
        "git_branch": branch,
        "detected_agent": _detect_agent(base, paths),
        "suggested_focuses": _attention_drafts(
            title,
            project_type,
            branch,
            documents,
        ),
        "privacy_scope": (
            "仅读取顶层目录名、常见项目说明/清单文件与 Git HEAD；"
            "未读取普通源码文件，也未上传完整项目。"
        ),
    }
