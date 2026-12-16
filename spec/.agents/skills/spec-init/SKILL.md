---
name: spec-init
description: 从一个想法或几段描述起步新项目的需求库（Spec Hub）：配置 spec.config.yaml、清理示例模块、通过提问确定模块与第一批页面，写出规范的需求文档并登记需求 ID 与验收场景。用户说「新项目」「从零开始写需求」「初始化需求库」「init spec」「把想法变成 PRD」时使用。
---

# 从想法起步新项目的需求库

目标：用最少的来回，把用户脑子里**已经确定**的东西变成可开发、可验收的第一版需求；没确定的明确标成待确认事项，不替用户做决定。

## 0. 准备

1. 找到需求库根目录：含 `spec.config.yaml` 的目录（独立仓库为根目录，嵌入项目通常为 `spec/`）。后续 `pnpm` 命令都在这里执行。
2. 读 `AGENTS.md`、`docs/standards/prd-guide.md`、`docs/standards/requirement-metadata.md`。
3. 没有 `node_modules/` 时执行 `pnpm install --frozen-lockfile`。

## 1. 访谈（每轮最多 3 个问题）

先看用户已经说了什么，已有的不再问。按需了解：

- 一句话：做什么、给谁用、解决什么问题。
- 核心场景：用户最常做的 2～3 件事，按重要性排序。
- 已确定的功能和明确**不做**的事。
- 代码放在哪：和需求库同一个仓库（嵌入，`layout: embedded`），还是单独的仓库（`layout: standalone`）。有几份需要分别追踪进度的代码（决定 `targets`）。

问题要具体、带建议和选项，例如：「首页先只做列表，还是列表加搜索？建议 A 只做列表，搜索放下一版。回复 A／B。」

## 2. 配置 `spec.config.yaml`

- `project.name`、`project.description` 按用户的说法填写。`positioning`（产品定位）只填用户确认过的原话，否则留空。
- `layout` 和 `targets`：至少一个实现目标。`id` 用简短英文（如 `app`），`path` 写代码相对需求库的位置，`acceptance` 默认 `fix`；如果是别人维护、只能验收的代码，用 `report`。
- `site.url`、`repo.commitUrl` 部署后再填。
- 执行 `pnpm spec targets` 确认。

## 3. 清理示例

征得用户同意后删除 `docs/modules/example/`、`public/prototypes/example/`、`docs/rules/item-title.md`。`delivery/examples/` 保留作参考。在 `docs/changelog.yaml` 记一条「初始化」。

## 4. 建模块与文档

1. 提出模块划分（名称、id、模块代码 `code`），**用户确认后**再执行 `pnpm new module <id> <名称>`。模块代码一经提交不可修改。
2. 需要独立评审或独立版本的功能用 `pnpm new feature <模块>/<专题> <名称> [文档代码]`；其他直接加页面：`pnpm new page <文档>/<页面id> <名称>`。
3. 填写正文：
   - `01-overview.mdx`：模块定位、功能目标、功能结构、整体流程（可用 PlantUML 代码块）。
   - `02-pages/*.mdx`：每个页面写 `PageContract`、`LogicSummary`，再按功能点（`#### 功能点 N｜名称`）写业务逻辑、交互逻辑、字段与状态、极值与异常。
   - `03-limits.mdx`：把确定的行为写成「验收场景」表（场景｜预期结果，预期要具体、可验证），把没确定的写进「待确认事项」（Q1、Q2…）。
   - 只写用户确认过的内容；空着的地方保留 `<Todo />`。
4. 在 `requirements.yaml` 登记：每个页面一条 `kind: page`，核心功能点 `kind: function` 加 `parent` 和 `source.anchor`，每条验收场景在 `acceptance_cases` 登记，`scenario` 与表格第一列完全一致。依赖未确认问题的需求或用例填写 `open_questions`。
5. 每份文档的 `changelog.yaml` 写 `v0.1`。

## 5. 检查与汇报

1. `pnpm spec lint` 必须通过；依赖已安装时再跑 `pnpm verify`，并用 `pnpm dev` 预览。
2. 向用户汇报：建了哪些模块和页面、需求 ID 列表、还有哪些待确认事项（附建议）、下一步建议（补原型用 `spec-prototype`，开始开发用 `spec-develop`）。

## 不要做

- 不编造产品定位、业务规则、数值上限、权限口径。
- 不一次抛出一长串问题；不把问题只写进文档就等用户去找。
- 不改 `src/`。
