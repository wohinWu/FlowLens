---
name: session-progress-log
description: >-
  Record each conversation turn's changes and progress into a single
  intermediate log file (.flowlens/events.jsonl) at the repo root. Use this
  skill in every turn where files were edited or meaningful progress was made,
  or when the user asks to keep a running progress/session log or journal.
---

# Session Progress Log

这是 FlowLens「用 Skill 维护中间文件」能力的最简测试版。它让 agent 把**每一轮对话中的
修改与进展**外化为一个中间文件，供 FlowLens（或人类）后续读取。

- 中间文件（唯一）：仓库根目录下 `.flowlens/events.jsonl`
- 每行一条 JSON 记录，schema 与 `Backend/flowlens_watcher.py` 消费的事件流一致
- 只追加、不覆盖历史

## 何时记录

在**每一轮**满足以下任一条件的对话结束前追加一条记录：

- 编辑/创建/删除了文件
- 完成了一个子步骤或产出了可验收结果
- 遇到阻塞（`blocked`）
- 任务完成（`done`）

纯问答、无改动、无进展的轮次可以跳过。

## 如何记录（首选：脚本）

在回答的最后一步运行（工作目录 = 仓库根）：

```bash
python .cursor/skills/session-progress-log/scripts/log_progress.py \
  --text "本轮做了什么（一句话中文摘要）" \
  --kind progress \
  --files 相对路径/文件A 相对路径/文件B \
  --next "下一步（可选）"
```

- `--kind` 取值：`progress` / `change` / `blocked` / `done` / `note`
- 脚本会自动补 `ts`、`time_local`、`role`，并在缺失时创建 `.flowlens/` 目录与文件

## 记录格式（若手动追加）

若无法运行脚本，可直接向 `.flowlens/events.jsonl` 追加一行：

```json
{"ts": 1719990420, "time_local": "2026-07-03T15:27:00+08:00", "role": "assistant", "kind": "progress", "text": "重构 LinkWorkThreadPanel 为单选显隐", "files": ["FlowLens/Assets/Scripts/UI/LinkWorkThreadPanel.cs"], "next": "同步文档"}
```

## 原则

- 一轮一条，摘要用中文，控制在一句话。
- `text` 描述「做了什么/为什么」，不要粘贴大段代码或隐私内容。
- 只追加，绝不重写或删除既有行。
