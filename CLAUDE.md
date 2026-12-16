<!-- spec-hub:start（由 pnpm agents install 生成；重新执行会覆盖本段，不要手改） -->
## 需求库（Spec Hub）

本项目的需求文档、需求 ID、HTML 原型和开发验收记录在 `spec/`（含 `spec.config.yaml`）。
处理需求，或按需求 ID 开发、验收之前，先读 `spec/AGENTS.md` 并遵守其中的规则。

- 需求工具在需求库目录执行：`pnpm --dir spec spec show <需求ID>`、`pnpm --dir spec verify`
- 只写已确认的需求；需要业务决定时在聊天中提问，不自行编造
- 需求库自带的 skill（已安装到本项目的 .agents/skills 与 .claude/skills）：
  - `spec-accept`：按 Spec Hub 验收用例逐条验收某个实现目标
  - `spec-develop`：按 Spec Hub 需求 ID 在代码仓库中开发功能
  - `spec-handover`：接手一个已有的需求库（Spec Hub 或同类需求文档站）
  - `spec-impact`：需求变更后检查影响
  - `spec-import`：把已有的需求文档（Markdown、Word、Notion/飞书导出、网页）或 HTML 原型整理进 Spec Hub 需求库
  - `spec-init`：从一个想法或几段描述起步新项目的需求库（Spec Hub）
  - `spec-locate`：在 Spec Hub 需求库里按页面名、功能描述、原型地址或模糊关键词定位需求 ID、文档、原型和验收用例
  - `spec-prototype`：按 Spec Hub 需求新建或更新可交互的 HTML 原型
  - `spec-update`：在 Spec Hub 需求库中新增或修改需求
<!-- spec-hub:end -->
