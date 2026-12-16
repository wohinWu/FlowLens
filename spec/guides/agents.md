# 在 Claude Code 和 Codex 里使用需求库

需求库给 Agent 准备了两层东西：

- **规则**：`AGENTS.md`，加上 `docs/standards/` 里的规范。规定什么能做、什么必须先问、怎么留痕。
- **skill**：9 个 `spec-*` 工作流（`.agents/skills/`），把规范拆成「起步、导入、定位、更新、原型、开发、验收、影响检查、接手」这些可直接调用的步骤。

skill 只是把规范变成步骤，两者不一致时以 `docs/standards/` 为准。

## Agent 怎么找到它们

| | Claude Code | Codex |
| --- | --- | --- |
| 规则 | 读 `CLAUDE.md`，其中的 `@AGENTS.md` 引入完整规则。子目录里的 `CLAUDE.md` 在读取该目录的文件时加载 | 从仓库根目录到当前目录，逐级读取每一层的 `AGENTS.md` |
| skill | `.claude/skills/<名称>/SKILL.md` | 从当前目录到仓库根目录，逐级扫描 `.agents/skills/`，再加上用户目录 `~/.agents/skills/` |
| 显式调用 | `/spec-develop EX-MAIN-002` | `$spec-develop EX-MAIN-002`；`/skills` 可查看列表 |
| 自动选用 | 按 skill 的 `description` 判断，直接说「实现 EX-MAIN-002」即可 | 同左 |

两边的 SKILL.md 是同一个开放格式，只是目录不同。模板以 `.agents/skills/` 为唯一来源，用 `pnpm agents sync` 复制到 `.claude/skills/`，不用符号链接，因为 Windows 上的 Git 默认不保留符号链接。`pnpm verify` 会检查两份是否一致。

**嵌入项目**时，Agent 一般从项目根目录启动，看不到 `spec/` 里的规则和 skill。所以要在 `spec/` 里执行 `pnpm agents install`，把 skill 装到根目录，并在根目录 `AGENTS.md`、`CLAUDE.md` 写一段指引。详见 [embedded.md](embedded.md)。

**其他工具**（Cursor、Copilot、OpenCode 等）：多数也支持 `.agents/skills/` 或 `AGENTS.md`。不支持 skill 的，用站内「公共规范 › Spec 使用说明」里的 Prompt。

## 9 个 skill

| skill | 什么时候用 | 会不会改文件 |
| --- | --- | --- |
| `spec-init` | 新项目：从想法到第一版需求 | 会，改配置和需求 |
| `spec-handover` | 接手别人的需求库 | 只读，另外输出导览 |
| `spec-import` | 把已有 PRD、Word、Notion 导出或 HTML 原型整理进来 | 会 |
| `spec-locate` | 找某个功能对应的需求 ID | 只读 |
| `spec-update` | 改需求、加页面、补验收场景 | 会 |
| `spec-prototype` | 新建或更新 HTML 原型 | 会 |
| `spec-develop` | 按需求 ID 在代码里实现 | 会，改代码、开发任务和实现状态 |
| `spec-accept` | 按验收用例验收，回写实现状态 | 会；`report` 模式不改代码 |
| `spec-impact` | 需求改了以后，查哪些开发任务受影响 | 只读 |

## 用得顺手的几个习惯

- **给 ID，不给描述**：「实现 EX-MAIN-002」比「做一下新建事项」准确得多。ID 可以在站点上点「复制」。
- **一次一件事**：导入一份大文档、开发一组需求，各开一个会话。大的导入可以先让 Agent 出映射方案（Claude Code 的 plan mode 很合适），确认后再动手。
- **看 diff 再提交**：重点看 `requirements.yaml`（ID、状态）和 `changelog.yaml`。
- **验收要看证据**：报告里每个「通过」都应该有截图、测试输出或接口记录。没有证据就是没验过。
- **回答问题就好**：Agent 问业务问题时回「1 选 A」，它会负责把结论写回文档。不要自己去改 YAML，又让 Agent 改一遍。

## 写自己的 skill

可以把团队的固定流程也做成 skill，例如「周报汇总需求进度」「把评审纪要转成待确认事项」。

```
.agents/skills/weekly-progress/
├── SKILL.md            必需
├── references/         可选：较长的参考资料，SKILL.md 里按需引用
└── scripts/            可选：辅助脚本
```

```markdown
---
name: weekly-progress            # 与目录名一致
description: 汇总本周需求库的变更与各实现目标的进度，输出周报。用户说「周报」「本周进度」时使用。
---

# 周报

1. 找到需求库根目录（含 spec.config.yaml）。
2. 读 docs/changelog.yaml 和各文档 changelog.yaml 中本周的条目；运行 pnpm spec list。
3. ……
```

要点：

- `description` 决定 Agent 会不会自动选用：写清「做什么」和「用户怎么说时用」。
- 正文写步骤和边界，比如「不要做什么」。规则细节引用 `docs/standards/`，不要复制。
- SKILL.md 控制在 500 行以内，长资料放 `references/`。
- **不要用 `spec-` 前缀**：`pnpm agents sync` 和 `install` 会复制并覆盖需求库自带的同名 `spec-*` 目录。自己的 skill 用别的名字，就不会被覆盖。它们也不会被自动复制，需要手动放进 `.claude/skills/`，或者自己写一个同步脚本。
- 来自第三方的 skill 本质上是给 Agent 的指令，引入前先读一遍。
