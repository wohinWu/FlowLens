# FlowLens（栖点）

当前迭代使用 [Godot 桌面原型](godot-perch/README.md)。产品方向、需求编号和验收场景统一维护在 [FlowLens 需求库](spec/README.md)。下文保留 Web 和 Unity 两版的历史说明。

> A game-inspired, local-first interface for observing human–AI collaboration without turning every AI action into another notification.  
> 一个以游戏化隐喻呈现人-AI协作进展的界面原型：减少频繁切换注意力，只在真正值得介入时提醒用户。

<p align="center">
  <img src="./docs/images/flowlens-welcome.png" alt="FlowLens welcome screen / FlowLens 欢迎界面" width="300" />
</p>

## Core idea / 核心思想

FlowLens treats ongoing AI work as something to **observe**, rather than a queue that the user must constantly supervise. A cognitive map records what the user cares about; independent work threads represent real conversations with AI agents. Structured progress is collected quietly, while blockers, decisions, direction changes, branches, and meaningful milestones become visible observation clues.

FlowLens 将持续进行的人与AI协作工作流视为需要**观察**的过程，而不是要求用户时刻监督的任务队列。观察地图结构化记录用户关心的事项，工作线程对应真实的 AI 对话单位；当AI执行的任务取得进展，FlowLens将自动提示出现观察线索，重要进展线索经过用户审阅后，FlowLens。

The user always keeps control: observation points can be edited, reassigned, handled manually, completed, or ignored. The telescope, birds, and nest journal turn system state into a calm visual metaphor instead of a conventional monitoring dashboard.

用户始终保留决定权：观察点可以修改、重新分配、手动记录、完成或停止观察。望远镜、鸟影和巢记将系统状态转化为低打扰的视觉提示。

## What it does / 核心功能

- Connect real Cursor, OpenAI Codex, or Claude Code conversations as independent work threads.  
  将 Cursor、OpenAI Codex 或 Claude Code 的真实对话连接为独立工作线程。
- Generate and edit a cognitive observation map from the current project context.  
  根据当前项目上下文生成并编辑认知观察地图。
- Assign observation points to AI conversations or keep them under manual observation.  
  将观察点分配给具体 AI 对话，也可保留为手动观察。
- Exchange local structured progress through the `.flowlens` protocol without storing agent API keys.  
  通过本地 `.flowlens` 协议交换结构化进展，不保存 AI Agent API Key。
- Surface only changes that may deserve human attention, then record important outcomes in the nest journal.  
  只呈现可能需要用户注意的变化，并将重要处理结果记录到巢记。

<p align="center">
  <img src="./docs/images/flowlens-workflow.png" alt="FlowLens interaction workflow / FlowLens 交互流程" width="1000" />
</p>

## Try the Web prototype / 推荐体验 Web 原型

The **Web prototype is the recommended demo** and the current primary implementation. It combines a React + TypeScript interface with a local FastAPI service, supports multiple folders and AI work threads, and can also be packaged as a desktop application.

**推荐通过 Web 原型体验 Demo**，它是当前的主要实现：React + TypeScript 前端配合本地 FastAPI 服务，支持多文件夹、多 AI 工作线程，也可打包为桌面应用。

```bash
cd web-flowlens
npm ci
npm run setup:server
npm run dev
```

See **[Web prototype setup, architecture, and packaging instructions](./web-flowlens/README.md)**.  
详细安装、架构与打包说明请查看 **[Web 原型 README](./web-flowlens/README.md)**。

## Two prototypes / 两个原型

### Web prototype / Web 原型

- `web-flowlens/`
- Current v4 thread-and-assignment model, local `.flowlens` protocol, WebSocket updates, observation map, telescope, reports, and journal.
- 当前 v4 工作线程与分配模型，包含本地协议、实时更新、观察地图、望远镜、观察线索与巢记。

### Unity prototype / Unity 原型

- `FlowLens/`
- The original game-oriented spatial prototype, including Welcome, Map, Telescope, Report, and Journal experiences.
- 最初的游戏化空间交互原型，包含欢迎、地图、望远镜、观察报告和巢记等体验。
- It remains a reference implementation for visual language and interaction experiments; setup notes are in [`FlowLens/场景搭建指引.md`](./FlowLens/场景搭建指引.md).
- 主要作为视觉语言和交互实验参考；场景配置见 [`FlowLens/场景搭建指引.md`](./FlowLens/场景搭建指引.md)。

## Repository contents / 仓库内容

- `web-flowlens/` — recommended Web demo, local service, desktop packaging, tests, and protocol documentation.  
  推荐的 Web Demo、本地服务、桌面打包、测试及协议文档。
- `FlowLens/` — Unity project, scenes, prefabs, scripts, and visual prototype assets.  
  Unity 工程、场景、预制体、脚本与视觉原型资源。
- `Backend/` — Python backend experiments used by the Unity-era prototype, including task decomposition and progress evaluation.  
  Unity 阶段使用的 Python 后端实验，包括任务拆分与进展评估。
- `docs/images/` — images used by this repository overview.  
  本仓库说明所使用的图片。

## Project status / 项目状态

FlowLens is a research and interaction prototype exploring how interfaces can reduce attention debt in human–AI collaboration. It is not yet a production task-management or monitoring system.

FlowLens 是一个研究与交互原型，用于探索界面如何减少人机协作中的“注意力债务”；目前并非生产级任务管理或监控系统。
