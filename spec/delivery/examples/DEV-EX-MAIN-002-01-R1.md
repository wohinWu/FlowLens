---
# 示例：DEV-EX-MAIN-002-01 的验收报告。模板见 docs/templates/agent/acceptance-report.md
report_id: DEV-EX-MAIN-002-01-R1
task_id: DEV-EX-MAIN-002-01
requirements: [EX-MAIN-002]
spec_commit: 0123456789abcdef0123456789abcdef01234567
target: app
code_repo: ../my-app
code_commit: fedcba987
environment: 本地 pnpm dev（http://localhost:5173），Chrome 131
tested_at: 2026-11-27
tester: 示例 Agent
result: passed
---

## 1. 摘要

| 需求 ID | 用例总数 | 通过 | 不通过 | 阻塞 | 未验证 | 不适用 |
| --- | --- | --- | --- | --- | --- | --- |
| EX-MAIN-002 | 2 | 2 | 0 | 0 | 0 | 0 |

## 2. 版本一致性

| 检查 | 结果 |
| --- | --- |
| 报告 target 与任务一致 | 是（app） |
| 报告 spec_commit 与任务一致 | 是 |
| `pnpm spec impact` 结果（验收时） | ✓ 需求未变化 |
| 验收所用标准版本 | `pnpm spec show EX-MAIN-002 --target app --at 0123456…` |
| 初次验收的产品代码提交 / 未提交改动 | `c0ffee123`，无未提交改动 |
| 最终验收的产品代码提交 / 未提交改动 | `fedcba987`（修复超长提示），无未提交改动 |
| 运行环境已加载上述最终代码版本的证据 | 页面底部版本号显示 fedcba9；截图 `qa/ex-main-002/version.png` |

## 3. 逐项验收

### 3.1 功能

| 验收用例 ID | 预期结果 | 实际结果 | 验收状态 | 证据 | 失败原因 |
| --- | --- | --- | --- | --- | --- |
| EX-MAIN-AC-001 | 输入「买牛奶」后回车，列表顶部出现「买牛奶」，状态为未完成；输入框清空并保持焦点。 | 与预期一致 | 通过 | `qa/ex-main-002/ac-001.png`；e2e `create-item.spec.ts` 通过 |  |

### 3.5 异常和极值

| 验收用例 ID | 预期结果 | 实际结果 | 验收状态 | 证据 | 失败原因 |
| --- | --- | --- | --- | --- | --- |
| EX-MAIN-AC-002 | 不输入或只输入空格时回车，提示「请输入事项标题」且不新建；输入 51 个字时提示「标题最多 50 个字」，保留输入。 | 修复后与预期一致 | 通过 | `qa/ex-main-002/ac-002-empty.png`、`ac-002-long.png` |  |

其余维度：无对应验收用例。

### 3.8 回归影响

| 验收用例 ID / 关联需求 | 预期结果 | 实际结果 | 验收状态 | 证据 | 失败原因 |
| --- | --- | --- | --- | --- | --- |
| EX-MAIN-003（共用列表） | 勾选后排到未完成之后 | 与预期一致 | 通过 | `qa/ex-main-002/regression.png` |  |

## 4. 遗留问题与反馈

无。

### 修复与复验记录（仅 fix 模式）

| 需求 / 用例 ID | 初次失败与证据 | 补齐或修复内容 | 代码版本 / 差异记录 | 测试与复验证据 | 最终结果及回归范围 |
| --- | --- | --- | --- | --- | --- |
| EX-MAIN-AC-002 | 输入 51 字被截断为 50 字后创建，未提示（`ac-002-before.png`） | 改为校验不通过时提示并保留输入 | `c0ffee123` → `fedcba987` | `ac-002-long.png`；单测 `title.test.ts` | 通过；回归 AC-001 通过 |

## 5. 结论

- 验收结论：EX-MAIN-002 在实现目标 app 上全部用例通过。
- 实现状态回写文件：`docs/modules/example/requirements.yaml`，字段 `targets.app.implementation_status`

| 需求 ID | 实现目标 | 旧值 | 新值（或保持原值） | 判定依据与证据 / 未变更原因 |
| --- | --- | --- | --- | --- |
| EX-MAIN-002 | app | 未登记（unknown） | accepted | AC-001、AC-002 实测通过，证据见第 3 节 |

- Spec 检查结果：`pnpm verify` 通过
