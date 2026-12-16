---
name: spec-import
description: 把已有的需求文档（Markdown、Word、Notion/飞书导出、网页）或 HTML 原型整理进 Spec Hub 需求库：拆成四部分文档、登记需求 ID 与验收场景、迁移原型与截图，并列出原文没写清的地方。用户说「把这份 PRD 放进需求站」「导入文档」「从 HTML 补写 Spec」「整合我的需求文档」时使用。
---

# 导入已有文档或原型

目标：内容**忠实迁移**，结构符合规范；原文没写的不补，含糊的列为待确认事项。

## 1. 读原文、定归属

1. 找到需求库根目录（含 `spec.config.yaml`），读 `AGENTS.md`、`docs/standards/prd-guide.md`、`docs/standards/requirement-metadata.md`。
2. 完整读原文。Word 用 pandoc 或文档工具转成 Markdown；HTML 原型在浏览器打开，逐个状态看过。
3. 用 `pnpm spec list` 看已有模块和文档，判断归属：
   - 属于已有模块的一个独立功能 → 功能专题 `pnpm new feature <模块>/<专题> <名称> [文档代码]`；
   - 是某个已有文档的补充 → 在原文档加页面或功能点；
   - 需要新的一级模块 → **先问用户**。
   归属不明显时给出建议和理由，请用户确认。

## 2. 映射到四部分

| 原文内容 | 放到 |
| --- | --- |
| 背景、目标、范围、整体流程、模块关系 | `01-overview.mdx` |
| 每个页面或界面、按钮级逻辑、字段、状态 | `02-pages/NN-<页面id>.mdx`，一个页面一个文件，功能点用 `#### 功能点 N｜名称` |
| 限制、权限、默认值、异常、验收标准、评审遗留问题 | `03-limits.mdx`（验收场景表、待确认事项表） |
| 原文出处、作者、日期 | `feature.yaml` / `module.yaml` 的 `sources`，加 `changelog.yaml` |

- 尽量保留原文措辞；可以重排结构，但不改业务含义。
- 跨文档共用的规则，抽到 `docs/rules/` 并用 `<Rule id>` 引用。
- 原文的「当前实现」「代码字段清单」这类研发细节可以保留，但要写明来源和日期，方便以后核对。

## 3. 原型与图片

- HTML 原型复制到 `public/prototypes/<模块>/`，保持单文件、可独立打开；外部 CDN 资源尽量内联或改为站内地址。用 `<Prototype src="/prototypes/…" title="图 N｜…">` 嵌入正文，并在 `requirements.yaml` 的 `prototypes` 登记（`relation`、`scope` 必填）。
- 截图放 `public/assets/<模块>/`，图注写清展示的状态。
- **原型里的演示数据和点击效果不等于业务规则**；正文没写、只在原型里出现的行为，列为待确认事项。

## 4. 登记与检查

1. `requirements.yaml`：页面 `kind: page`，核心功能点 `kind: function` 加 `parent` 和 `source.anchor`，验收场景在 `acceptance_cases` 登记。原文已有编号的，在 `title` 或 `note` 保留原编号便于对照。
2. 实现状态：原文说明「已上线」「已实现」时，只有用户确认对应哪个实现目标，才登记 `targets`；否则不填。
3. `changelog.yaml` 写首版：`从《原文名》导入`。
4. `pnpm spec lint`，再跑 `pnpm verify`。

## 5. 汇报

- 映射表：原文章节 → 新位置（文件和锚点）。
- 没迁移的内容及原因，例如过时、重复、与已有需求冲突。
- 待确认事项清单，附建议。冲突项给出选项，请用户决定。

## 不要做

- 不补写原文没有的规则、数值或权限；不把原型演示效果当需求。
- 不覆盖已有文档的已确认内容；有冲突时先问。
