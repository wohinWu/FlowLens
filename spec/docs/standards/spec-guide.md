---
title: Spec 使用说明
order: 0
status: 已启用
summary: 按场景调用 skill 或复制 Prompt：从想法起步、维护需求、同步原型、开发与验收。
---

<div class="spec-prompts">

本需求库按「人做决定、Agent 执行、文档留痕」的方式协作：你在聊天里说清楚要做什么，回答 Agent 提出的业务问题；Agent 按规范写文档、登记需求 ID、开发、验收并回写实现状态。完整流程见 [Agent 使用规范](/standards/agent-guide)，写法见 [需求文档编写规范](/standards/prd-guide)。

### 怎么调用

| 工具 | 用 skill（推荐） | 不用 skill |
| --- | --- | --- |
| Claude Code | 输入 `/spec-develop TL-MAIN-005 目标 godot`，也可以直接描述要做的事 | 复制下方对应场景的 Prompt |
| Codex | 输入 `$spec-develop TL-MAIN-005 目标 godot`，也可以直接描述要做的事 | 同上 |
| 其他 Agent | 多数支持 `.agents/skills/` 的工具可直接用 | 同上 |

skill 放在需求库的 `.agents/skills/`（Codex 等读取）和 `.claude/skills/`（Claude Code 读取）。需求库嵌在项目的 `spec/` 子目录时，在 `spec/` 下执行 `pnpm agents install`，把 skill 和说明装到项目根目录。

Prompt 中的 `【…】` 换成实际信息。需求 ID 从 [需求 ID 索引](/requirements) 复制；实现目标用 `pnpm spec targets` 查看。HTML 原型中的展示、示例数据和点击效果，不能自动当作已确认的业务规则。

### 场景速查

| 场景 | skill | 适合 |
| --- | --- | --- |
| [从想法起步](#从想法起步) | `spec-init` | 新项目，只有想法或几段描述 |
| [接手已有需求库](#接手已有需求库) | `spec-handover` | 从同事或旧项目接手，先摸清现状 |
| [导入已有文档或原型](#导入已有文档或原型) | `spec-import` | 已有 PRD（Markdown、Word、Notion 导出）或 HTML 原型，要整理进本库 |
| [先找到要改的需求](#先找到要改的需求) | `spec-locate` | 只知道页面名或功能描述，不知道需求 ID |
| [更新一个需求](#更新一个需求) | `spec-update` | 调整业务逻辑、权限、状态、字段或异常处理 |
| [按 Spec 更新 HTML 原型](#按-spec-更新-html-原型) | `spec-prototype` | 需求写清楚了，原型要跟上 |
| [按需求交给 Agent 开发](#按需求交给-agent-开发) | `spec-develop` | 在代码仓库里实现需求 |
| [验收产品实现](#验收产品实现) | `spec-accept` | 按验收用例验收，并回写实现状态 |
| [检查需求更新影响](#检查需求更新影响) | `spec-impact` | 需求改了，要知道哪些开发任务还在用旧版本 |

### 遇到问题时怎么回复

需要你做业务决定时，Agent 会直接在聊天里说明具体问题、影响和建议，并给出简短选项。你可以回复「1 选 A，2 选 B」，也可以直接说想法，不用去 Markdown、YAML 或任务文档里找填写位置。

Agent 根据你的回复维护确认记录；涉及需求变更时，同步更新正文、验收登记、changelog 和开发基线。已回答的问题不会重复问。文档里的「待确认事项」用于追踪，不代替聊天提问；Agent 只暂停依赖答案的部分，其余工作继续。没有回复不等于同意。

### 从想法起步

适合：新项目，只有一个想法或几段描述。skill：`spec-init`。

```text
请在需求库【需求库目录】按 Spec Hub 规范起步一个新项目。
项目一句话：【做什么、给谁用】
核心场景：【用户最常做的 2～3 件事】
已经确定的功能：【列出来；不确定的也写上，标明「未定」】
先读 AGENTS.md、docs/standards/prd-guide.md、docs/standards/requirement-metadata.md。
配置 spec.config.yaml（项目名、实现目标），删除示例模块，按已确定的内容建立模块和第一批页面，登记需求 ID 与验收场景，运行 pnpm verify。
不确定的地方在聊天里逐个问我，给出建议和选项；没确认的写进待确认事项，不要编造。
```

### 接手已有需求库

适合：从同事或旧项目接手一个已有的需求库。skill：`spec-handover`。

```text
我要接手需求库【目录或仓库地址】。请只读梳理，不修改需求内容：
1. 读 README、AGENTS.md、spec.config.yaml、docs/changelog.yaml，运行 pnpm spec targets、pnpm spec list、pnpm spec lint；
2. 说明站点怎么运行、怎么发布、我需要哪些账号权限；
3. 列出进行中的开发任务与验收（delivery/tasks 最近的文件）、未关闭的待确认事项、未提交改动；
4. 写一份接手导览，以及一份要当面问前任的问题清单。
```

### 导入已有文档或原型

适合：已经有 PRD（Markdown、Word、Notion 导出）或先做了 HTML 原型，要整理成本库的结构。skill：`spec-import`。

```text
请把【文件路径／原型地址】整理进需求库【需求库目录】。
归属：【现有模块／新专题／不确定，请建议】；已有需求：【需求 ID／尚未登记】。
已确认的业务口径：【规则与范围；没有就写「以原文为准，原文未写的不确定」】。
按 AGENTS.md 和 docs/standards/prd-guide.md 拆成四部分文档，登记需求 ID、验收场景和原型关联，写 changelog，运行 pnpm verify。
原文没写的不要补；原型的演示效果不等于业务要求。和已有需求冲突的地方列出来问我。
```

### 先找到要改的需求

适合：只有页面名称、功能描述或原型地址，还不知道该改哪份文档。skill：`spec-locate`。

```text
请在需求库【需求库目录】中定位【模块／页面／功能／原型地址】。
先读 AGENTS.md 和 docs/standards/agent-guide.md，用 pnpm spec list、pnpm spec show 查找。
给出需求 ID、文档、原型和验收入口；有歧义或缺失时说明。本次只定位，不修改。
```

### 更新一个需求

适合：已经有需求，需要调整业务逻辑、权限、状态、字段或异常处理。skill：`spec-update`。

```text
请更新需求库【需求库目录】的【需求 ID／页面名称】。
已确认的变更：【变更内容与范围】。
按 AGENTS.md 和 docs/standards/prd-guide.md 更新正文及必要的原型、验收登记和 changelog，运行 pnpm verify。
需要我决定的内容直接在聊天提问，给出建议和选项；继续已明确的部分，最后给出变更摘要、受影响的开发任务（pnpm spec impact）和检查结果。
```

### 按 Spec 更新 HTML 原型

适合：需求已写清楚，要让原型与布局、状态和交互保持一致。skill：`spec-prototype`。

```text
请按需求【需求 ID】更新需求库【需求库目录】的 HTML 原型。
原型地址：【站内地址，含必要查询参数；新建时写「新建」】。
调整内容：【页面区域、状态与交互】。
按 AGENTS.md 和 docs/standards/prd-guide.md 执行，保留已有原型地址；验证相关交互，在 requirements.yaml 登记原型关联，运行 pnpm verify。
原型与正文冲突时以正文为准并告诉我，需要我决定的在聊天中给出问题和选项。
```

### 按需求交给 Agent 开发

适合：要在代码仓库中实现需求。skill：`spec-develop`。

```text
请实现需求【需求 ID 列表】，范围：【本次范围】。
需求库：【需求库目录】；实现目标：【pnpm spec targets 中的 id】，代码在该目标登记的位置。
先读需求库的 AGENTS.md 和 docs/standards/agent-guide.md，按规范读取需求、记录基线、在 delivery/tasks 建开发任务再开发。
前置检查的 ✗ 逐项说明对本次范围的影响；需要我决定时在聊天提问并给出建议，只暂停受影响部分。
完成后给出代码变更、检查结果和待验收内容，按证据把实现状态更新为 in_progress 或 implemented。
```

### 验收产品实现

适合：按验收用例验收某个实现目标，并回写实现状态。skill：`spec-accept`。验收方式取决于该实现目标在 `spec.config.yaml` 中的 `acceptance`：`fix` 验收后直接补齐缺失实现、修复 bug 并复验；`report` 只验收、记录问题，不改代码。请提供可访问的环境与测试账号的取得方式，不要把密码写进报告。

```text
请验收需求【需求 ID 列表】，实现目标：【id】。
需求库：【需求库目录】。自动查找对应开发任务和被验收的代码版本；找不到任务时说明并核查可用的验收基线，需要我选择时在聊天说明具体差异和建议。
环境：【URL／启动方式】；账号与角色：【取得方式】。
按需求库的 AGENTS.md 和 docs/standards/agent-guide.md 执行，验收方式按该实现目标的 acceptance（fix／report）。
没有实际验证的不能记为通过。给出验收报告、修复与复验结果（fix）、实现状态变更及阻塞项，运行 pnpm verify。
```

### 检查需求更新影响

适合：需求已经变更，要知道哪些开发任务还在用旧版本。skill：`spec-impact`。

```text
请检查需求库【需求库目录】的需求更新影响。
关注范围：【需求 ID／文档 ID／两个提交】。
按 AGENTS.md 和 docs/standards/agent-guide.md 运行 pnpm spec impact；有提交范围时补充 pnpm spec diff。
列出受影响的任务和需要补开发或验收的内容；需要选择基线时在聊天给出具体差异和建议，不自行切换。
```

### 规范与模板

| 需要查什么 | 入口 |
| --- | --- |
| 文档结构、原型与截图、版本记录 | [需求文档编写规范](/standards/prd-guide) |
| ID、关联、实现目标与实现状态 | [需求 ID 与元数据规范](/standards/requirement-metadata) |
| 开发前置检查、基线、验收证据 | [Agent 使用规范](/standards/agent-guide) |
| 全部需求 ID | [需求 ID 索引](/requirements) |
| 全部 HTML 原型 | [原型索引](/prototypes) |

开发任务与验收报告模板在 `docs/templates/agent/`，任务和报告存放在 `delivery/tasks/`（或 `spec.config.yaml` 的 `tasks` 指定的目录）。

</div>

<script src="/scripts/spec-prompts.js" defer></script>

<style>
.prompt-block { margin: 18px 0 28px; }
.prompt-toolbar { display: flex; justify-content: flex-end; padding-bottom: 8px; }
.prompt-copy {
  padding: 4px 12px;
  border: 1px solid var(--line);
  border-radius: 7px;
  background: white;
  color: var(--green);
  font: inherit;
  font-size: 12px;
  cursor: pointer;
}
.prompt-copy:hover { background: var(--soft); }
.prompt-copy:focus-visible { outline: 2px solid var(--green); outline-offset: 3px; }
.prompt-block pre { margin-top: 0; }
.spec-prompts pre {
  padding: 20px 24px;
  border: 1px solid var(--line);
  border-radius: 12px;
  background: #f3f5f1 !important;
  color: var(--ink) !important;
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  font-size: 13px;
  line-height: 1.9;
}
.spec-prompts pre code, .spec-prompts pre span {
  color: inherit !important;
  white-space: inherit;
}
</style>
