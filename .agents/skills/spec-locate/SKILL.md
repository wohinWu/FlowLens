---
name: spec-locate
description: 在 Spec Hub 需求库里按页面名、功能描述、原型地址或模糊关键词定位需求 ID、文档、原型和验收用例，只读不改。用户说「这个功能的需求在哪」「找一下需求 ID」「这个原型对应哪个需求」时使用，也作为更新、开发、验收前的第一步。
---

# 定位需求

1. 找到需求库根目录（含 `spec.config.yaml`）。
2. 按线索查找：
   - 已知 ID 或前缀：`pnpm spec show <ID>`，可以是需求 ID、验收用例 ID 或文档 ID（如 `EX-MAIN`）。
   - 原型地址：`pnpm spec show /prototypes/<模块>/<文件>.html`，反查关联的需求。
   - 模块名：`pnpm spec list <模块id>`。
   - 只有描述：在 `docs/modules/**/requirements.yaml` 中搜 `title`，再在 `docs/modules/**/02-pages/` 正文里搜关键词，交叉确认。
3. 输出：
   - 需求 ID、标题、类型（页面 / 功能点 / 共用规则）、父需求；
   - 文档与文件路径加锚点，站点地址（`spec.config.yaml` 的 `site.url` 加 `pnpm spec show` 给出的路径）；
   - 关联原型、验收用例、未关闭的待确认事项；
   - 各实现目标的实现状态。
4. 有多个候选时全部列出并说明区别，请用户选择；完全找不到时说明找过哪些地方，并建议用 `spec-update` 新建。

**只读**：不修改任何文件。不要猜一个最像的 ID 就当成答案。
