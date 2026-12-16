# FlowLens 栖点 · 需求库

本目录根据 [Spec Hub 模板的嵌入指南](https://github.com/wohinWu/spec-hub-template/blob/2c27f68ddcc00f265ba99ce4669ad5681c3149ff/guides/embedded.md) 建立，模板基线为 `2c27f68`。需求和实现共用 FlowLens 的 Git 历史。当前只追踪 [Godot 桌面版](../godot-perch/README.md)，目标 ID 为 `godot`。Unity 与 Web 原型仅供历史参考。

## 从这里开始

Windows 可双击 [start.cmd](start.cmd) 启动本地需求站。也可使用 Node.js 22.12 以上版本和 pnpm 10.32.1，从仓库根目录执行以下命令。

```sh
pnpm --dir spec install --frozen-lockfile
pnpm --dir spec dev
```

打开 [本地首页](http://127.0.0.1:4321/)，按模块浏览，或从 [需求索引](http://127.0.0.1:4321/requirements) 复制编号。只需阅读规范时也可以直接打开下面的源文件。

| 模块 | 从哪里读 | 边界 |
| --- | --- | --- |
| NJ 巢记 | [原型现状](docs/modules/journal/04-source.mdx) | 暂留空，只保留用户反馈与参考图，尚未确定用途或首屏 |
| TL 望远镜 | [桌面陪伴](docs/modules/telescope/02-pages/01-perch.mdx) · [取景与拍摄](docs/modules/telescope/02-pages/02-camera.mdx) | 常驻、展开、构图、合焦、重拍 |
| OB 观察来源 | [关联项目](docs/modules/observation/02-pages/01-link.mdx) · [候选进展](docs/modules/observation/02-pages/02-candidates.mdx) | 明确来源、自动发现、用户确认、手动补记 |
| CL 收藏与成就 | [生境选择](docs/modules/collection/02-pages/01-habitat.mdx) · [个人图鉴](docs/modules/collection/02-pages/02-atlas.mdx) | 条件随机、重复收录、跨项目收藏、自我激励 |

## 用一条需求贯穿开发与验收

例如，用户反馈「合焦后按不下快门」。先定位 [取景与拍摄](docs/modules/telescope/02-pages/02-camera.mdx) 中的 `TL-MAIN-005` 与 `TL-MAIN-006`。运行以下命令可查阅功能、关联规则和验收用例。

```sh
pnpm --dir spec spec show TL-MAIN-005 --target godot
pnpm --dir spec spec list telescope
pnpm --dir spec spec impact
pnpm --dir spec verify
```

1. 先区分需求变更与实现缺陷。需要改行为时，用 `spec-update` 同步页面、验收表、元数据和版本记录。未决定的内容不得作为开发依据。
2. 开发时用 `spec-develop` 按 ID 建任务，在 [delivery/tasks](delivery/tasks) 记录需求基线提交和目标。原型参数与截图仅供参照。
3. 用 `spec-accept` 逐条记录结果，区分 Windows、macOS、自动化和真实用户反馈。只有能覆盖该需求的证据才可以回写验收状态。初次导入未做正式产品验收，索引里的「未知」不表示未开发。
4. 用 `spec-impact` 查受改动影响的任务。提交前执行 `pnpm --dir spec verify`。根目录的 [校验工作流](../.github/workflows/spec-verify.yml) 还会检查 PR 没有移除已分配的编号，并比对嵌入的工作流副本。

## 维护入口

- [产品交互规范](docs/standards/ui-ux.md) 与 [公共业务规则](docs/rules) 供各模块复用。每条规则只在一处维护。
- [需求编写规范](docs/standards/prd-guide.md)、[编号规范](docs/standards/requirement-metadata.md)、[开发验收约定](docs/standards/agent-guide.md) 和 [模板](docs/templates/) 定义协作流程。示例 ID 只演示格式。
- 修改 `spec/.agents/skills/` 后，在本目录执行 `pnpm agents install --root ..`，将同一份流程同步给根目录的 Codex 与 Claude Code。
- 本轮依据 2026-12-16 的产品讨论和 `48f8c17` 的 Godot 原型整理。旧版的预先拆解整张地图、手工分配线程等机制未直接迁入。巢记明确用途后再补页面与用例，同时更新对应模块的 `sections`。
- 本地预览只监听回环地址。未配置公开发布、自动部署或远端同步。
