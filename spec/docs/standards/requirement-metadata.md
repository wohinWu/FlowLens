---
title: 需求 ID 与元数据规范
order: 3
status: 已启用
summary: 需求唯一 ID、验收用例 ID、原型关联与统一元数据结构。Agent 通过需求 ID 定位 PRD、原型和验收标准。
---

本规范让开发 Agent 能通过一个需求 ID 准确找到需求正文、HTML 原型、公共规则和验收标准。元数据集中在每份需求文档目录下的 `requirements.yaml`。需求正文仍写在 `01–04` 四部分文件里，元数据不复制正文。

Agent 接到开发任务后的读取流程见 <a href="/standards/agent-guide">Agent 使用规范</a>。

**在网站上查看 ID：** 每个页面标题下方显示需求 ID、各实现目标的实现状态、原型数和验收用例数；功能点、共用规则的标题下方显示各自的 ID；验收场景表格增加「验收用例 ID」列；文档封面显示文档 ID。点击 ID 打开 <a href="/requirements">需求 ID 索引</a>，可以按 ID 或标题搜索。点击「复制」可以复制 ID，直接用于给 Agent 派任务。这些标记都在显示时从 `requirements.yaml` 生成，不写进 PRD 正文。

### 一、ID 体系

| 对象 | 格式 | 示例 | 定义位置 |
| --- | --- | --- | --- |
| 模块代码 | 2–6 位大写字母 | `EX` `USER` `PAY` `PROJ` | `docs/modules/<模块id>/module.yaml` 的 `code` |
| 文档 ID | `<模块代码>-<文档代码>`，文档代码 2–8 位大写字母 | `EX-MAIN`、`PROJ-WF` | `requirements.yaml` 的 `doc_id` |
| 需求 ID | `<文档 ID>-NNN`，三位流水号 | `EX-MAIN-002`、`PROJ-WF-003` | `requirements.yaml` 的 `requirements[].requirement_id` |
| 验收用例 ID | `<文档 ID>-AC-NNN` | `EX-MAIN-AC-001` | `requirements.yaml` 的 `acceptance_cases[].id` |
| 待确认事项 | 文档内 `Qn` 或 `Q-NN`，跨文档写 `<文档 ID>#Qn` | `Q1`、`Q-01`、`EX-MAIN#Q1` | 03「待确认事项」：有序列表第 n 条，或表格第一列的编号 |
| 开发任务 ID | `DEV-<主需求 ID>-NN` | `DEV-EX-MAIN-002-01` | 开发任务文件 frontmatter `task_id` |
| 验收报告 ID | `<开发任务 ID>-RN` | `DEV-EX-MAIN-002-01-R1` | 验收报告 frontmatter `report_id` |

各模块的代码在其 `module.yaml` 的 `code` 中定义，`pnpm spec list` 会列出全部模块与代码。

模块主文档也需要一个文档 ID，文档代码建议用 `MAIN`，如 `EX-MAIN`。

#### 需求的三种类型（kind）

| kind | 含义 | 定位方式 | 要求 |
| --- | --- | --- | --- |
| `page` | 页面：`02-pages` 下的一个文件 | `source.file` 指向整个页面文件 | 每个页面文件必须且只能对应一条 |
| `function` | 页面内的核心功能（功能点） | `source.file` + `anchor`（HTML id 或标题锚点）或 `heading` | 必须填写 `parent`，指向所属页面需求 |
| `rule` | 文档级共用规则：在 01 概览或 03 限制中、被多个页面共用 | `source.file` + `anchor` | 跨文档共用的规则应移到 `docs/rules/`，用 `rules` 字段引用 |

#### ID 稳定性规则

1. **ID 创建后不改**。页面改名只改 `title`，PRD 文件改序号、改路径只改 `source`。专题迁移到其他模块后 ID 也保留，前缀记录的是创建时的模块。
2. **不复用、不删除**。不再适用的需求保留原 ID，并在变更记录中说明停用去向；已停用的验收场景标 `retired: true`。`pnpm spec lint` 会和 HEAD 比较，删除已提交的 ID 会报错。
3. **新编号取下一个未使用的号**，不按页面或表格位置重排。
4. **拆分与合并**：拆分时原 ID 保留给主体部分，拆出部分用新 ID，并用 `related_requirements` 关联。合并时保留一个 ID，另一个保留登记并在 `note` 写明停用去向。
5. **全局唯一**。需求 ID、验收用例 ID、文档 ID 在全站范围内不得重复，由 `pnpm spec lint` 检查。

仅调整需求或验收用例归属文档时，保留已有需求 ID、验收用例 ID，并在接收文档的 `legacy_requirement_prefixes` 登记原文档 ID。该文档的新需求按自己的 `doc_id` 编号。

### 二、元数据结构

每份需求文档（模块主文档或功能专题）目录下放一个 `requirements.yaml`。下表中的「维护方式」说明了每个字段从哪里来。能从 Git、`changelog.yaml` 或 PRD 正文自动取得的字段，一律不手工填写。

| 字段 | 含义 | 维护方式 |
| --- | --- | --- |
| `requirement_id` | 需求唯一 ID | 手工，创建后不改 |
| `module_id` | 所属一级模块 id | 文档级写一次，lint 检查与所在目录一致 |
| `title` | 需求名称 | 手工；必须与 PRD 页面标题 / 章节标题一致，lint 检查 |
| `kind` / `parent` / `source` | 类型、父需求、PRD 位置 | 手工 |
| `spec_version` | 需求所在文档的版本号 | **自动**：`changelog.yaml` 最新一条的 `version` |
| `targets.<实现目标>.implementation_status` | 对应代码仓库的实现状态 | 研发或产品维护；Agent 验收后按下文规则和证据回写本次实现目标 |
| `related_requirements` | 关联需求：`{ id, relation, note }` | 手工，只写一个方向；反向关系由工具反查 |
| `prototypes` | 关联原型：`{ url, relation, scope }` | 手工 |
| `rules` | 引用的公共业务规则 id（`docs/rules/<id>.md`） | 手工 |
| `open_questions` | 关联的待确认事项 `Qn` | 手工 |
| `acceptance_cases` | 该需求的验收用例 | **自动**：由验收用例的 `covers` 反查 |
| `updated_at` | 需求最后更新时间 | **自动**：Git 中来源章节最后一次发生变化的提交 |

状态取值：

| 字段 | 取值 |
| --- | --- |
| `targets.<实现目标>.implementation_status` | `not_started` 未开始 · `in_progress` 开发中 · `implemented` 已实现（待验收） · `accepted` 已验收 · `unknown` 未知 |

实现状态仅用于分别记录各实现目标的交付进度，不作为开发前置审批状态。需求内容有冲突、缺少必要规则或验收依据时，按 Agent 使用规范反馈。

#### 实现目标

同一份需求可能由不同的代码仓库或版本实现，例如「主应用」和「对外发布版」，或「自己维护的新版」和「别人维护、只能验收的旧版」。每个需要单独追踪进度的代码位置称为一个**实现目标**，在需求库根目录的 `spec.config.yaml` 中登记：

```yaml
targets:
  - id: app              # 创建后不要改
    name: 主应用
    path: ../my-app      # 代码在本机的位置
    acceptance: fix      # fix：验收时可修复；report：只验收、记录问题
```

执行 `pnpm spec targets` 查看当前项目登记的实现目标。所有实现目标共用需求 ID 和验收用例 ID，实现状态分别登记在单条需求的 `targets.<实现目标>` 下，未登记的显示「未知」：

```yaml
targets:
  app:
    implementation_status: accepted
  prod:
    implementation_status: unknown
```

需求 ID 索引按实现目标分列显示状态；`pnpm spec show` 和 `pnpm spec list` 可加 `--target <实现目标>` 只看一个目标。实现状态必须归属明确的实现目标。

#### 验收后回写实现状态

`acceptance: fix` 的实现目标验收、修复并复验后，回写 `targets.<该目标>.implementation_status`；`acceptance: report` 的实现目标仅验收后回写，不修改产品代码。状态写入当前 `requirements.yaml`，验收标准仍按任务记录的 Spec 基线读取。

| 最终有证据支持的结果 | 回写值 |
| --- | --- |
| 已覆盖该需求完整范围，全部适用用例通过、至少一项实际通过，不适用项均有理由，无失败、阻塞或未验证项 | `accepted` |
| 已确认需求实现完整，但尚有待验收项，例如缺少某角色账号，暂不能完成全部验证 | `implemented` |
| 已确认部分实现、存在未修复 bug 或修复后复验仍失败 | `in_progress` |
| 已实际确认整个需求尚未开始实现 | `not_started` |
| 仅部分验收且不足以判定整条需求、无法访问环境或其他原因导致证据不足 | 保留原值；原来未登记时保持未登记（索引显示 `unknown`），在报告写明原因 |

`implemented` 需有实现完整的依据，不能仅因验收阻塞而填写。实际验证推翻旧状态时，应据实下调，例如原为 `accepted`、本次发现未修复 bug，则改为 `in_progress`。不得用状态回写掩盖失败或阻塞。

只回写本次验收有证据支持的需求及实现目标，不自动修改父页面、关联需求或其他实现目标。报告记录旧值、新值、判定依据与证据路径；流程与报告要求见 [Agent 使用规范](/standards/agent-guide#五验收报告)。

`relation` 取值：`depends_on` 依赖 · `extends` 在其基础上扩展 · `related` 相关 · `conflicts` 存在冲突（Agent 必须先反馈）。

#### 文件结构

```yaml
doc_id: EX-MAIN
module_id: example
context:                        # 开发本文档任何需求前都要读的章节
  - { file: 01-overview.mdx, heading: 模块定位, title: 模块定位 }
requirements:
  - requirement_id: EX-MAIN-001
    title: 事项列表
    kind: page
    source: { file: 02-pages/01-item-list.mdx }
    targets: { app: { implementation_status: not_started } }
    prototypes:
      - { url: /prototypes/example/item-list.html, relation: primary, scope: 整个页面：列表、空状态、新建输入框与完成勾选 }
  - requirement_id: EX-MAIN-002
    title: 新建事项
    kind: function
    parent: EX-MAIN-001
    source: { file: 02-pages/01-item-list.mdx, anchor: 功能点-1新建事项 }
    rules: [item-title]
    related_requirements: []    # - { id: EX-MAIN-003, relation: depends_on, note: 说明 }
    open_questions: []
acceptance_source: { file: 03-limits.mdx, heading: 验收场景 }
acceptance_cases:
  - { id: EX-MAIN-AC-001, scenario: 输入标题后回车新建, covers: [EX-MAIN-002], dimension: 功能 }
```

完整示例：`docs/modules/example/requirements.yaml`。模板：`docs/templates/feature/requirements.yaml`。

`context` 的 `file` 相对于当前文档目录，也可引用其他文档的章节，例如 `../management/03-limits.md`。

### 三、原型关联

1. 原型以站内地址标识（如 `/prototypes/example/item-list.html`），地址不变，因此不另设原型 ID。
2. 关联关系只在需求一侧登记：`prototypes: [{ url, relation, scope }]`。
   - `relation`：`primary` 表示主原型，布局与交互以它为准；`reference` 表示参考，只看 `scope` 说明的部分。
   - `scope` 必填，写明本需求用的是原型的哪一部分（如「图 1 事项列表中的新建输入框」）。
   - 同一文件的不同演示状态用查询参数区分，如 `/prototypes/example/item-list.html` 和 `/prototypes/example/item-list.html?empty`。
3. 一个需求可以关联多个原型，一个原型也可以被多个需求关联。反查某个原型关联了哪些需求：`pnpm spec show /prototypes/example/item-list.html`。
4. PRD 正文里嵌入的每个原型（`<Prototype src>` 或 `<iframe src>`）都必须登记到至少一条需求，否则 lint 报错。

### 四、验收用例

1. 验收场景和预期结果的正文写在 PRD 的 03「验收场景」表格里（第一列为场景，第二列为预期结果）。`requirements.yaml` 只登记 ID 和关联关系，不复制正文。
2. `scenario` 必须和表格第一列的文字完全一致，用作定位。PRD 修改场景名称时同步修改 `scenario`，ID 不变。
3. 表格的每一行都必须有验收用例 ID，每个 ID 只对应一行，由 lint 检查。
4. `covers` 列出该用例验证的需求 ID，可以有多个。`dimension` 取以下之一：`功能` `业务逻辑` `权限` `状态` `异常和极值` `UI` `交互` `回归`。
5. 依赖未关闭的待确认事项的用例，要填写 `open_questions`。

### 五、维护流程

| 操作 | 要做的事 |
| --- | --- |
| 新增功能专题 | `pnpm new feature …` 会同时生成 `requirements.yaml`。填写 `doc_id`（文档代码需经产品确认）和默认状态 |
| 新增页面 | `pnpm new page …` 之后，在 `requirements.yaml` 中加一条 `kind: page`，编号取下一个未用号 |
| 新增核心功能 | 加一条 `kind: function`，`parent` 指向页面，`source.anchor` 指向功能点标题 |
| 新增验收场景 | 在 03 验收表加行，再在 `acceptance_cases` 加一条，编号取下一个未用号 |
| 修改需求内容 | 修改 PRD 正文，在 `changelog.yaml` 加一条记录（可在 `requirements` 字段列出受影响的需求 ID），ID 不变 |
| 实现状态变化 | 研发或产品维护；Agent 验收后按证据回写本次需求、实现目标的状态，并在报告记录旧值、新值和依据 |

提交前执行 `pnpm verify`，它会先执行 `pnpm spec lint`。
