# delivery/ — 开发任务与验收报告

Agent 基于本 Spec 开发时产生的开发任务和验收报告。规范见 `docs/standards/agent-guide.md`（站点：公共规范 › Agent 使用规范）。这里的文件不进入站点构建。

```
delivery/
├── tasks/      开发任务与验收报告（一个任务一个文件：<task_id>.md，报告：<task_id>-RN.md）
└── examples/   基于示例模块（EX-MAIN-002）的开发任务与验收报告示例
```

- 模板：`docs/templates/agent/dev-task.md`、`docs/templates/agent/acceptance-report.md`
- 检查需求更新影响了哪些任务：`pnpm spec impact`（默认扫描 `delivery/tasks/`，可用 `--tasks <目录>` 指定其他目录，例如产品代码仓库中的任务目录）
- 任务也可以放在产品代码仓库中，只要 frontmatter 含 `task_id`、`requirements`、`spec_commit`。
