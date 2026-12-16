# 协作路线图：从一个人到多人、多 Agent

模板目前面向「一个人 + Agent」。这份路线图说明怎样一步步扩展成多人协作的在线需求文档。每个阶段都只在上一阶段跑顺之后再做。

**贯穿始终的原则**

1. **Git 是唯一事实来源。** 网页编辑、评论、Agent 自动化，最后都要落到 `docs/` 里的一次提交。这样版本、审计和需求基线才不会分叉。
2. **决定由人做，留痕由 Agent 做。** 业务取舍在聊天或评审里由人确认，Agent 负责写回正文、待确认事项和 changelog。
3. **ID 和基线不动摇。** 多人协作时最容易出乱子的是 ID 冲突和「按哪个版本开发」，现有的 `pnpm spec lint` 和 `pnpm spec impact` 是协作的底座。

## 阶段 0：一个人用（现在）

已经具备：本地预览、`pnpm verify`、9 个 skill、Vercel 或 GitHub Pages 发布、PR 自动校验（`.github/workflows/verify.yml`）。

## 阶段 1：小团队用 Git 协作（几乎不用写代码）

| 要做的事 | 怎么做 |
| --- | --- |
| 仓库放在组织下 | GitHub Organization 或公司 GitLab；托管平台也用团队账号，人员变动时不用转移 |
| 主分支保护 | 必须走 PR；*Spec verify* 设为必过检查 |
| 按模块指定负责人 | `.github/CODEOWNERS`：`docs/modules/payment/ @alice`，改到该模块时自动请她评审 |
| PR 模板 | `.github/pull_request_template.md`：勾选「已跑 pnpm verify」「已写 changelog」「新 ID 已登记」「待确认事项已更新」 |
| 用预览链接评审 | Vercel 给每个 PR 生成预览地址，评审人直接看渲染后的页面 |
| 角色约定 | 产品：写需求、做决定；研发：实现、维护实现状态；Agent：执行和留痕。谁能改哪个实现目标的状态写进规范 |

**多人同时新增 ID**：两个 PR 都取了「下一个编号」，后合并的会被 `pnpm spec lint` 拦下（ID 重复）。约定合并前先 rebase 并重新取号；需求多的模块可以按人划分号段。

## 阶段 2：让不碰 Git 的人参与（在线阅读、评论、编辑）

| 需求 | 可评估的做法 | 说明 |
| --- | --- | --- |
| 在页面上评论 | 预览部署自带的评论工具（如 Vercel Comments）；或每页挂一个基于 GitHub Discussions 的评论区（如 Giscus） | 评论是讨论，不是结论；结论由 Agent 整理进待确认事项 |
| 只让团队看 | 托管平台的访问保护、SSO，或前置一层访问网关（如 Cloudflare Access） | 需求文档常含未公开信息 |
| 网页上改文字 | 基于 Git 的 CMS（如 TinaCMS、Decap CMS、Keystatic），编辑后生成提交或 PR | MDX 组件和 `requirements.yaml` 的编辑体验因工具而异，先试点「只改正文」 |
| 从评论直接到修改 | 在 PR 或 Issue 里 @ Agent（Claude Code / Codex 的 GitHub 集成），让它按 `spec-update` 改，再由人评审 | 依旧走 PR，ID 和基线规则不变 |

## 阶段 3：多 Agent 协作与自动化

| 自动化 | 触发 | 产出 |
| --- | --- | --- |
| 需求变更影响评论 | 改了 `docs/` 的 PR | 机器人在 PR 下评论 `pnpm spec impact` 的结果：哪些开发任务受影响 |
| 开发任务自动开工 | 打了「ready」标签、带需求 ID 的 Issue | Agent 按 `spec-develop` 在代码仓库开 PR，并关联开发任务文件 |
| 定期验收 | 定时，或部署到测试环境之后 | Agent 按 `spec-accept` 跑验收，提交报告和状态回写的 PR |
| 进度看板 | 每次合并 | 从 `requirements.yaml` 汇总各实现目标的状态（站点的「需求 ID 索引」已经是雏形） |

人仍然在环里：Agent 需要业务决定时，在 PR 或 Issue 里提问并 @ 负责人；没有答复不等于同意。

## 阶段 4：权限、签字与审计

- **确认留痕**：待确认事项表的「确认人」列写人名和日期；关键决定要求在 PR 中由对应模块的 CODEOWNER 批准。
- **状态权限**：用 CODEOWNERS 或 CI 检查，限制谁能把实现状态改成 `accepted`，例如必须附验收报告文件。
- **审计**：Git 历史就是完整的审计记录，`pnpm spec diff <from> <to>` 可以回答「这两个版本之间需求变了什么」。

## 建议的下一步

1. 加 PR 模板和 CODEOWNERS（阶段 1，半小时）。
2. 写一个 GitHub Action，在 PR 下自动评论 `pnpm spec impact` 的结果（阶段 3 里最容易、收益最高的一项）。
3. 选一个模块试点在线评论，观察一个月，再决定要不要上网页编辑。
