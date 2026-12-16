---
# 示例：基于示例模块 EX-MAIN-002「新建事项」的开发任务。真实任务放在 delivery/tasks/，模板见 docs/templates/agent/dev-task.md
task_id: DEV-EX-MAIN-002-01
title: 事项列表支持新建事项
requirements: [EX-MAIN-002]
acceptance_cases: []                # 留空 = EX-MAIN-002 关联的全部验收用例（AC-001、AC-002）
spec_commit: 0123456789abcdef0123456789abcdef01234567   # 示例值；真实任务填 git rev-parse HEAD 的结果
spec_versions: { EX-MAIN: v0.1 }
target: app
code_repo: ../my-app
code_base_commit: 89abcdef0
status: in_review
owner: 示例负责人
created_at: 2026-11-27
---

## 1. 开发目标

用户在事项列表顶部输入标题并回车即可新建事项；标题不合法时不创建并就地提示。

## 2. 对应需求

| 需求 ID | 标题 | 类型 | 本任务实现目标的实现状态 |
| --- | --- | --- | --- |
| EX-MAIN-002 | 新建事项 | 页面内核心功能（属于 EX-MAIN-001） | 未开始 → 开发中 |

## 3. Spec 版本

| 项目 | 值 |
| --- | --- |
| Spec Git Commit | `0123456789abcdef0123456789abcdef01234567` |
| 文档版本 | EX-MAIN v0.1（2026-11-27） |
| 读取命令 | `pnpm spec show EX-MAIN-002 --target app --at 0123456789abcdef0123456789abcdef01234567` |

## 4. 对应 PRD

- PRD：`docs/modules/example/02-pages/01-item-list.mdx`#功能点-1新建事项
- 父页面：EX-MAIN-001 事项列表（同一文件）
- 上下文：`01-overview.mdx`「模块定位」；`03-limits.mdx`「待确认事项」

## 5. 对应 HTML 原型

| 原型地址 | 文件 | 关系 | 本任务使用范围 |
| --- | --- | --- | --- |
| /prototypes/example/item-list.html | `public/prototypes/example/item-list.html` | primary（父页面登记） | 新建输入框、错误提示位置 |

## 6. 相关业务规则

- 公共规则 `docs/rules/item-title.md`：去掉首尾空格后不能为空，最多 50 个字。
- 全局 UX/UI 规范：状态「待补充」，视觉细节按原型与现有组件实现，依据记在第 11 节。

## 7. 关联模块与影响范围

- 同页面功能点 EX-MAIN-003（完成与撤销完成）共用列表渲染，回归：勾选后排序不变。

## 8. 验收标准

| 验收用例 ID | 维度 | 场景 | 待确认 |
| --- | --- | --- | --- |
| EX-MAIN-AC-001 | 功能 | 输入标题后回车新建 |  |
| EX-MAIN-AC-002 | 异常和极值 | 标题为空或超长 |  |

## 9. 本次开发范围

**包含：** 新建输入框、回车提交、标题校验与内联提示、新事项置顶。

**不包含：** 完成与撤销完成（EX-MAIN-003）、自动归档（待确认 Q1）。

## 10. 不允许修改的内容

- 开发过程中不自行变更 Spec 业务口径；用户在聊天中明确确认的变更，由 Agent 更新 Spec、版本记录和基线。
- 验收阶段：实现目标 `app` 为 `acceptance: fix`，验收时可按 Spec 补齐和修复并复验。
- EX-MAIN-003 的行为不在本次范围；共用的列表组件修改后须回归第 7 节。

## 11. 前置检查与反馈记录

| # | 检查项与结果 | 影响的需求 / 用例及范围（或不影响的原因） | 聊天问题与建议 / 处理依据 | 答复记录（谁 / 日期 / 结论，Agent 整理） | 状态及后续操作 |
| --- | --- | --- | --- | --- | --- |
| 1 | ✗ UX/UI 规范状态为「待补充」 | 只影响提示文字的颜色与字号 | 按原型实现，不提问 | — | 已处理，继续 |
| 2 | ✓ 验收用例 2 条 | — | — | — | — |

可继续的范围：全部。

暂停的范围与等待的具体答案：无。

## 12. 基线变更记录

| 日期 | 原 spec_commit | 新 spec_commit | 原因（pnpm spec impact 结果） | 确认人 |
| --- | --- | --- | --- | --- |
