---
name: spec-update
description: 在 Spec Hub 需求库中新增或修改需求：新建模块、专题、页面、功能点或验收场景，调整业务逻辑、权限、状态、字段、异常处理，并同步需求 ID 登记、changelog 和受影响的开发任务。用户说「改一下需求」「加一个页面」「补验收场景」「这个规则要变」时使用。
---

# 更新需求

## 1. 定位与读取

1. 找到需求库根目录（含 `spec.config.yaml`），读 `AGENTS.md` 和 `docs/standards/prd-guide.md`。
2. 用 `spec-locate` 的方法找到要改的需求 ID 与文件；`pnpm spec show <ID>` 读完整上下文，包括关联需求、共用原型、规则和待确认事项。
3. 区分两类改动：用户**已确认**的变更直接写；含糊或影响其他需求的部分，先在聊天里问（具体问题、建议、选项，一次不超过 3 个），继续写已明确的部分。

## 2. 修改

| 要做的事 | 操作 |
| --- | --- |
| 新模块 | 先经用户确认；`pnpm new module <id> <名称>`，模块代码确认后不可改 |
| 新功能专题 | `pnpm new feature <模块>/<专题> <名称> [文档代码]` |
| 新页面 | `pnpm new page <文档>/<页面id> <名称>`，按提示在 `requirements.yaml` 登记 `kind: page` |
| 新功能点 | 页面里加 `#### 功能点 N｜名称`，登记 `kind: function`、`parent`、`source.anchor`（标题的 slug，如 `功能点-2完成与撤销完成`） |
| 改业务逻辑 | 编辑对应 `02-pages/*.mdx`；规则被两处以上使用时移到 `docs/rules/` |
| 新验收场景 | 03 验收表加一行，在 `acceptance_cases` 登记新 ID（取下一个未用编号），`scenario` 与第一列完全一致 |
| 关闭待确认事项 | 把结论写进正文，在待确认事项表标明「已确认：结论（谁，日期）」，保留编号；从相关需求的 `open_questions` 移除 |

规则：

- 页面改名只改 `title`（`requirements.yaml` 的 `title` 同步改），不改 `anchor`，不改原型地址。
- ID 不改号、不删除、不复用；不再适用的标 `deprecated`（需求）或 `retired: true`（用例），并在 `note` 写去向。
- 跨文档引用用 `<Ref to="模块/专题#锚点" />`，目标不存在时构建会失败。

## 3. 记录与检查

1. 在该文档 `changelog.yaml` 最上方加一条：`version`（小改动升第三位，结构性改动升第二位）、`date`、`note`，可加 `requirements: [受影响的 ID]`。
2. `pnpm spec lint`，再跑 `pnpm verify`。
3. `pnpm spec impact`：列出因本次修改受影响的开发任务，告诉用户哪些任务需要重新读取需求或补验收。

## 4. 汇报

变更摘要（改了什么、为什么、依据哪条确认）、新增或变更的 ID、受影响的任务、仍未确认的问题。

## 不要做

- 不把推测写成需求；不只在文档里留问题就结束。
- 不改实现状态，除非用户明确给出验收结论，此时按 `spec-accept` 的规则处理。
