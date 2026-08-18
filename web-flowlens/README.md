# FlowLens Web Prototype / FlowLens Web 原型

FlowLens Web is the recommended way to try FlowLens. It is a local-first React application with a small FastAPI service that connects observation points to real Cursor, OpenAI Codex, or Claude Code conversations.

FlowLens Web 是体验 FlowLens 的推荐方式。它由本地运行的 React 前端和轻量 FastAPI 服务组成，可将观察点连接到真实的 Cursor、OpenAI Codex 或 Claude Code 对话。

<p align="center">
  <img src="../docs/images/flowlens-welcome.png" alt="FlowLens Web / FlowLens Web 原型" width="680" />
</p>

## Requirements / 运行要求

- Node.js 18+
- Python 3.11+
- Windows, macOS, or Linux
- An existing Cursor, OpenAI Codex, or Claude Code environment

FlowLens does not require or store an AI API key. You send the generated instruction to an AI conversation yourself.

FlowLens 不需要也不会保存 AI API Key；你需要自行把系统生成的指令发送到正在使用的 AI 对话中。

## Quick start / 快速启动

From the repository root:

在仓库根目录执行：

```bash
cd web-flowlens
npm ci
npm run setup:server
npm run dev
```

Then open:

启动后访问：

```text
http://127.0.0.1:5173
```

`npm run dev` starts both the Web interface and the local FastAPI service. The first setup creates `web-flowlens/.venv` and installs the Python dependencies.

`npm run dev` 会同时启动 Web 界面和本地 FastAPI 服务。首次设置会创建 `web-flowlens/.venv` 并安装 Python 依赖。

## Try the main flow / 体验主要流程

1. Select **Start New Observation / 开始新的观察**.
2. Choose a local project folder.
3. Select the AI Agent and the conversation you want to connect.
4. Copy the generated instruction into that AI conversation.
5. Return to FlowLens and load the generated observation map.
6. Edit observation points and assign them to AI work threads.
7. Use the Map, Telescope, Reports, and Nest Journal to follow meaningful changes.

The selected project folder must be writable. FlowLens creates a local `.flowlens/` directory there for structured progress files; it does not scan the full source tree during ongoing observation.

所选项目文件夹需要具备写入权限。FlowLens 会在其中创建本地 `.flowlens/` 目录用于交换结构化进展；持续观察期间不会扫描完整源码。

## Local production mode / 本地生产模式

```bash
npm run build
npm start
```

Open `http://127.0.0.1:8000`. FastAPI serves the built Web application, API, and WebSocket from the same local address.

访问 `http://127.0.0.1:8000`。FastAPI 会从同一本地地址提供构建后的网页、API 和 WebSocket。

> FlowLens needs local filesystem access, so this prototype is designed to run on the user's computer rather than as a static public website.  
> FlowLens 需要访问用户授权的本地文件夹，因此当前原型适合在用户电脑上运行，而不是部署为纯静态公共网站。

## Optional desktop package / 可选桌面打包

```bash
npm run setup:desktop
npm run package:desktop
```

The generated application is placed in `release/`. Desktop packages must be built on their target operating system.

生成结果位于 `release/`。桌面程序需要在对应的目标操作系统上构建。

## Verification / 验证

```bash
npm run verify
```

This runs TypeScript checks, the production build, and the local service unit tests.

该命令会执行 TypeScript 检查、生产构建和本地服务单元测试。

## More documentation / 更多文档

- [Detailed development notes / 原开发说明存档](./README.development.md)
- [System architecture and data model / 系统架构与数据模型](./系统说明.md)
- [Repository overview / 返回项目总览](../README.md)
