---
# 开发任务模板：复制为 <task_id>.md，放在 delivery/tasks/（或产品仓库约定目录）。规范：docs/standards/agent-guide.md
task_id: DEV-<主需求ID>-NN          # 如 DEV-EX-MAIN-001-01
title: <一句话任务名称>
requirements: [<主需求ID>]          # 本次开发对应的需求 ID，主需求放第一位
acceptance_cases: []                # 留空 = 上述需求关联的全部验收用例；只做部分时逐个列出
spec_commit: <40 位 SHA>            # 创建任务时 Spec 仓库 HEAD（git rev-parse HEAD），核对相关未提交差异，按规范第六节选定真实基线
spec_versions: { <文档ID>: <版本> }  # 如 { EX-MAIN: v0.1 }，取自 pnpm spec show 的 spec_version
target: <实现目标 id>               # spec.config.yaml 的 targets，pnpm spec targets 可查
code_repo: <产品代码仓库路径或地址>
code_base_commit: <开发起点提交>
status: draft                       # draft / blocked / ready / in_progress / in_review / done / cancelled
owner: <任务负责人>
created_at: <YYYY-MM-DD>
---

<!-- 本文件每一节都按 `pnpm spec show <需求ID> --target <实现目标> --at <spec_commit>` 的输出填写，不要凭记忆或推测填写。 -->

## 1. 开发目标

<!-- 一到三句话：本次要交付什么，用户能完成什么。只写 PRD 中已有的目标。 -->

## 2. 对应需求

| 需求 ID | 标题 | 类型 | 本任务实现目标的实现状态 |
| --- | --- | --- | --- |
| <ID> |  |  |  |

## 3. Spec 版本

| 项目 | 值 |
| --- | --- |
| Spec Git Commit | `<spec_commit>` |
| 文档版本 | <文档ID> <版本>（<日期>） |
| 读取命令 | `pnpm spec show <ID> --target <实现目标> --at <spec_commit>` |

## 4. 对应 PRD

<!-- 文件路径 + 锚点 + 站点地址；function 类需求同时列出父页面；列出文档 context 章节 -->
- PRD：`<路径>`#<锚点>
- 上下文：

## 5. 对应 HTML 原型

| 原型地址 | 文件 | 关系 | 本任务使用范围 |
| --- | --- | --- | --- |
|  | `public/…` | primary / reference |  |

## 6. 相关业务规则

<!-- docs/rules 公共规则、文档级共用规则（kind: rule）、depends_on / extends 的原有需求、全局 UX/UI 规范及其状态 -->
-

## 7. 关联模块与影响范围

<!-- 双向关联需求、共用原型的其他需求、子功能；说明本次需要回归的范围 -->
-

## 8. 验收标准

<!-- 列出本任务范围内的验收用例 ID，预期结果以 PRD 为准（不在此改写）。带待确认事项的用例单独标记。 -->

| 验收用例 ID | 维度 | 场景 | 待确认 |
| --- | --- | --- | --- |
|  |  |  |  |

## 9. 本次开发范围

**包含：**

-

**不包含：**

-

## 10. 不允许修改的内容

- 开发过程中不自行变更 Spec 业务口径；用户在聊天中明确确认的需求变更，由 Agent 按规范第三节更新 Spec、版本记录和基线。进入验收后，按 Agent 使用规范补真实截图、记录证据，并回写本次需求、本实现目标的实现状态；不改其他实现目标或未验收需求的状态。
- 验收阶段：实现目标为 `acceptance: fix` 时，按 Spec 补齐缺失实现、修复 bug 并复验；为 `acceptance: report` 时只验收和记录问题，不修改产品代码。
- 本次范围以外的需求所对应的行为；共用组件的修改须保证第 7 节列出的关联需求不受影响。
- <!-- 任务特有的限制：如不得修改的接口、数据结构、目录 -->

## 11. 前置检查与反馈记录

<!-- Agent 填写并维护。逐项核查 pnpm spec show 的 ✗ 对本次范围的实际影响；需决策的问题必须在聊天中提问，不能只留在本表。
用户直接在聊天回答，Agent 如实整理答复人、日期和结论；未答复不得代填。仅暂停依赖答案的部分，继续独立工作。
版本追踪问题单独记录处理操作，不当作业务问题交给用户填写。 -->

| # | 检查项与结果 | 影响的需求 / 用例及范围（或不影响的原因） | 聊天问题与建议 / 处理依据 | 答复记录（谁 / 日期 / 结论，Agent 整理） | 状态及后续操作 |
| --- | --- | --- | --- | --- | --- |
| 1 |  |  |  |  |  |

可继续的范围：

暂停的范围与等待的具体答案：

<!-- 全部可执行部分均被阻塞时才将任务状态设为 blocked；有独立工作可继续时记录部分阻塞并继续。 -->

## 12. 基线变更记录

| 日期 | 原 spec_commit | 新 spec_commit | 原因（pnpm spec impact 结果） | 确认人 |
| --- | --- | --- | --- | --- |
