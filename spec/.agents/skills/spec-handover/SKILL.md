---
name: spec-handover
description: 接手一个已有的需求库（Spec Hub 或同类需求文档站）：只读梳理运行方式、发布方式、权限、进行中的开发与验收、未关闭的待确认事项和未提交改动，输出接手导览和要问前任的问题清单。用户说「接手」「交接」「同事离职」「这个需求站怎么用」「handover」时使用。
---

# 接手已有需求库

目标：让接手的人在一小时内知道「这东西怎么跑、怎么发布、现在进行到哪、我缺什么权限、要问前任什么」。**全程只读，不修改需求内容。**

## 1. 摸清形态

1. 找到需求库根目录（含 `spec.config.yaml`）。找不到时说明这不是 Spec Hub 结构，改按 README 与目录结构梳理。
2. 读 `README.md`、`AGENTS.md`、`spec.config.yaml`、`package.json`，以及部署配置（`vercel.json`、`.github/workflows/`、其他 CI 配置）。
3. 判断形态：独立仓库还是嵌在项目里（`layout`），实现目标有哪些（`pnpm spec targets`），各目标的 `path` 在本机是否存在。

## 2. 跑起来（能跑才跑）

- 依赖已安装或可以安装时：`pnpm spec lint`、`pnpm spec list`；时间允许再跑 `pnpm verify`。
- 记录 Node、pnpm 版本要求，以及 README 里只适用于前任电脑的路径或环境变量（例如写死的本机路径）。

## 3. 盘点现状

| 盘点项 | 怎么查 |
| --- | --- |
| 最近在做什么 | `docs/changelog.yaml` 最近 10 条；各文档 `changelog.yaml` 最新版本 |
| 进行中的开发与验收 | `delivery/tasks/` 按修改时间排序的最新文件；`status` 不是 `done` 的任务；`pnpm spec impact` |
| 未关闭的待确认事项 | 各文档 `03-limits` 的「待确认事项」；`pnpm spec show` 前置检查中的 ✗ |
| 实现进度 | `pnpm spec list`（各实现目标的状态分布） |
| 未提交 / 未推送的改动 | `git status --porcelain -- docs public delivery`、`git log origin/HEAD..HEAD --oneline`（仓库很大时限定路径，避免超时） |
| 发布与权限 | 远程仓库地址与归属；托管平台（Vercel / GitHub Pages / 其他）与项目归属；自定义域名 |

源码是压缩包而不是 Git 仓库时要特别指出：没有 Git 历史，「已提交 ID 不得删除」检查和 `spec diff / impact` 都不可用，应尽快拿到原仓库，或者先 `git init` 做初始提交。

## 4. 输出

1. **接手导览**（Markdown）：一句话结论（是否需要重新部署、需要哪些权限），以及运行方式、发布方式、目录地图、日常命令、硬编码需替换清单、建议阅读顺序。写到用户指定位置；未指定时放在需求库之外，避免混进需求内容。
2. **待问前任清单**：账号与权限转移（代码仓库、托管平台）、未推送改动、进行中的任务和口头确认但未回写的结论、测试环境与账号的取得方式。
3. 在聊天里给出最关键的 1～3 个风险和下一步建议。

## 不要做

- 不修改 `docs/`、`public/`、`spec.config.yaml`；不改实现状态。
- 不把密码、令牌等敏感信息写进导览。
