# 需求库（Spec Hub）— Agent 维护说明

本目录是项目的需求库：一个 Astro 静态站，加上一套需求元数据工具。需求正文在 `docs/`，HTML 原型和截图在 `public/`，项目配置在 `spec.config.yaml`。

维护需求时只改 `docs/`、`public/`、`spec.config.yaml`，**不改 `src/`**：导航、首页、索引都由文件自动生成。

## 先确认位置

- **需求库根目录**是含 `spec.config.yaml` 的目录。独立仓库时就是仓库根目录；嵌入项目时通常是 `spec/`，也可以在项目根目录执行 `pnpm --dir spec …`。下文所有 `pnpm` 命令都在需求库根目录执行。
- `pnpm spec targets` 查看**实现目标**：每个目标对应一份代码（本机路径、远程仓库、分支），以及验收方式。`acceptance: fix` 表示验收时可以修复代码，`acceptance: report` 表示只验收、记录问题。
- 依赖未安装时（没有 `node_modules/`）先执行 `pnpm install --frozen-lockfile`。需要 Node.js ≥ 22.12 与 pnpm 10（`corepack enable`）。

## 读哪些规范

| 要做的事 | 先读 |
| --- | --- |
| 写或改需求 | `docs/standards/prd-guide.md`（文档结构、组件、维护规则） |
| 登记需求 ID、验收用例、原型关联、实现状态 | `docs/standards/requirement-metadata.md` |
| 按需求开发或验收 | `docs/standards/agent-guide.md`（读取顺序、何时必须先问、基线、验收证据） |
| 不知道从哪开始 | `docs/standards/spec-guide.md`（按场景的入口） |

## 结构

- 一级产品模块：`docs/modules/<模块id>/module.yaml`，`code` 是需求 ID 前缀。新增一级模块要经用户确认。
- 每份文档是一个模块主文档或一个功能专题（`docs/modules/<模块>/<专题>/feature.yaml`），由四部分组成：`01-overview.mdx`、`02-pages/NN-<页面id>.mdx`、`03-limits.mdx`、`04-source.mdx`，另有 `changelog.yaml` 和 `requirements.yaml`。
- 二级导航目录由 `feature.yaml` 的 `group` 生成，不要在 `src/` 里给某个文档写特殊导航。
- 公共业务规则在 `docs/rules/`，用 `<Rule id>` 引用；跨文档链接用 `<Ref to>`。
- 原型放在 `public/prototypes/<模块>/`，截图放在 `public/assets/<模块>/`。
- 开发任务和验收报告放在 `delivery/tasks/`，模板在 `docs/templates/agent/`，示例在 `delivery/examples/`。
- `docs/modules/example/` 是模板自带的示例，可以整体删除。

## 常见指令怎么做

| 指令 | 对应 skill | 操作 |
| --- | --- | --- |
| 新项目起步 | `spec-init` | 访谈、配置 `spec.config.yaml`、建模块与第一批页面 |
| 接手已有需求库 | `spec-handover` | 只读梳理，输出接手导览和待问清单 |
| 导入已有文档或 HTML | `spec-import` | 拆成四部分，登记 ID，标出没确认的内容 |
| 找需求 | `spec-locate` | `pnpm spec list`、`pnpm spec show` |
| 新增模块、专题、页面 | `spec-update` | `pnpm new module`、`feature`、`page`，按提示在 `requirements.yaml` 登记 |
| 修改业务逻辑 | `spec-update` | 改对应 `02-pages/*.mdx`，加 changelog |
| 新增验收场景 | `spec-update` | 在 03 验收表加行，在 `acceptance_cases` 登记新 ID |
| 更新或新建 HTML 原型 | `spec-prototype` | 编辑 `public/` 下的文件，地址不变 |
| 按需求 ID 开发 | `spec-develop` | `pnpm spec show <ID> --target <目标>`，建开发任务，再开发 |
| 验收 | `spec-accept` | 按用例逐条验收，写报告，按证据回写实现状态 |
| 需求改了，查受影响的任务 | `spec-impact` | `pnpm spec impact`、`pnpm spec diff` |

## 必须遵守

1. **只写已确认的内容。** 不确定的写 `<Todo />` 或放进「待确认事项」，不要编造需求。需要用户做业务决定时，在聊天里给出具体问题、建议和选项，一次不超过 3 个，不要只写进文档后等待。
2. 改了需求，就在该文档 `changelog.yaml` 最上方加一条（version / date / note）。版本号只在这里维护。
3. 共用规则放 `docs/rules/` 用 `<Rule id>` 引用；跨文档链接用 `<Ref to>`；不要复制规则正文。
4. 不改已有页面锚点（`anchor`），也不改原型地址。
5. 需求 ID、验收用例 ID 一经提交，不改号、不删除、不复用；不再适用时标 `deprecated` / `retired`。实现状态只按验收证据回写本次需求、本实现目标的状态，不联动修改其他目标或未验收的需求。`acceptance: report` 的实现目标只验收，不修改其代码。
6. 提交前执行 `pnpm verify`（需求元数据校验 + skill 一致性 + 构建 + 全站链接与锚点检查），必须通过。

## 维护 skill

`.agents/skills/` 是 skill 的唯一来源（Codex 读取），`.claude/skills/` 是复制品（Claude Code 读取）。改了 skill 之后执行 `pnpm agents sync`；嵌入项目时执行 `pnpm agents install`，把 skill 和说明装到项目根目录。
