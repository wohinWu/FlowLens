---
name: spec-develop
description: 按 Spec Hub 需求 ID 在代码仓库中开发功能：读取需求上下文包、逐项核查前置检查、记录 Spec 基线、建立开发任务文件，再在对应实现目标的代码里实现并自测。用户说「实现 EX-MAIN-002」「按需求开发」「把这个需求做出来」「develop <需求ID>」时使用。
---

# 按需求 ID 开发

完整规则见需求库 `docs/standards/agent-guide.md`，本 skill 是执行顺序；两者不一致时以规范为准。

## 1. 确定范围与实现目标

1. 找到需求库根目录（含 `spec.config.yaml`），读 `AGENTS.md` 和 `docs/standards/agent-guide.md`。
2. `pnpm spec targets`：确定本次的实现目标（`--target`）与代码位置（`path`）。用户没说而目标不止一个时，先问。
3. `pnpm spec show <需求ID> --target <目标>`：拿到上下文包和前置检查。多个需求逐个执行。

## 2. 前置检查（不是一票否决）

`pnpm spec show` 中的每个 ✗ 都要说明原因，以及它对本次范围的影响：

- 关联未关闭的待确认事项：只暂停依赖答案的部分。在聊天里提问，给出具体问题、建议和选项。
- 缺少验收用例：说明哪些行为无法验证；建议先用 `spec-update` 补验收场景，或者请用户确认验收口径。
- UX/UI 规范「待补充」：按原型和现有组件完成视觉细节，并记录依据，不因此暂停。
- PRD 与原型冲突：以 PRD 正文为准，并告诉用户。
- 需求 ID 不存在：不猜，用 `spec-locate` 找候选，请用户确认。

## 3. 记录基线、建任务

1. 在需求库所在仓库执行 `git rev-parse HEAD`，得到 `spec_commit`。检查 `docs/`、`public/` 有没有和本次相关的未提交改动（`pnpm spec show` 会提示）。有的话，按规范第六节处理：能提交就先提交，不能就说明差异。
2. 复制 `docs/templates/agent/dev-task.md` 为 `delivery/tasks/DEV-<主需求ID>-NN.md`（或 `spec.config.yaml` 的 `tasks` 目录），按 `pnpm spec show <ID> --target <目标> --at <spec_commit>` 的输出逐节填写，不要凭记忆填。示例见 `delivery/examples/`。
3. 第 11 节记录前置检查结果、问过的问题和用户的答复（答复人、日期、结论）。

## 4. 开发

1. 进入实现目标的代码目录（`path`），读项目自己的 `AGENTS.md`、`CLAUDE.md`、README，遵守它的约定。
2. 按读取清单：PRD 正文 → 上下文章节 → 公共规则 → UX/UI → 原型（`primary` 以原型为准，`reference` 只看 `scope`）→ 验收用例 → 关联需求。
3. 只做任务第 9 节「包含」的范围；原型里有、正文没写的行为，不要顺手做。
4. 为每条验收用例找到验证方式（自动化测试优先），开发完自测一遍。
5. 用户在聊天里确认的业务变更，按 `spec-update` 同步到需求库，并更新任务的基线变更记录。

## 5. 收尾

1. 实现状态：开始开发时，可以把本需求、本实现目标的 `implementation_status` 设为 `in_progress`；确认完整实现后设为 `implemented`（待验收）。`accepted` 只能由 `spec-accept` 根据实测证据写。
2. 任务 `status` 改为 `in_review`；`pnpm verify`。
3. 汇报：代码变更（文件、提交）、自测结果、待验收的用例、仍未确认的问题。

## 不要做

- 不自行决定权限、默认业务值、状态流转、异常处理这类业务取舍。
- 不修改其他实现目标或其他需求的状态。
- 不把代码审阅当作验收通过。
