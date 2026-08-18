# FlowLens Web

当前原型采用 Thread Inventory + Cognitive Map：一个工作线程对应一段连续的 AI 对话上下文，观察点表达用户接下来希望推进或持续留意的事项，两者通过 Thread Assignment 连接。文件夹只是项目与协议的存放位置。

当前 `web-flowlens` 不调用自有 LLM API。项目理解和持续小结来自用户已经在使用的 AI Agent。

完整系统构成、数据语义和用户路径见 [系统说明](./系统说明.md)。

FlowLens（栖点）的独立 Web 原型。前端与为 Web MVP 精简过的 FastAPI 服务都位于本目录，不再依赖仓库根目录中的 Unity 后端。

## 项目结构

```text
web-flowlens/
├─ src/                 React / TypeScript 前端
├─ server/              Web 专用 FastAPI 服务
│  ├─ main.py           API、WebSocket 与生产静态托管
│  ├─ protocol.py       .flowlens 协议生成
│  ├─ watcher.py        v4 多对话线程 watcher
│  └─ schemas.py        snake_case API 模型
├─ desktop/             Windows / macOS 桌面壳与打包配置
├─ scripts/run.mjs      跨平台联合启动器
├─ public/              Web 美术资源
└─ dist/                生产构建产物
```

内置服务只保留 Web 原型所需能力：

- 路径校验与有限元数据读取
- v4 AI 对话线程协议生成与初始化结果校验
- Cursor、OpenAI Codex、Claude Code 统一 `.flowlens` 接入
- 多文件夹、多线程 watcher
- 手动观察线索
- WebSocket 普通线程进展、协议诊断与观察线索推送
- 生产环境静态文件托管

它不包含网页聊天抓取、Playwright、`/start-session`、`/agent/progress-context` 或 AI Agent 私有 API。

## 首次设置

```powershell
cd web-flowlens
npm ci
npm run setup:server
```

需要 Node.js 18 或更高版本。`package-lock.json` 应纳入版本控制，以保证依赖安装可复现。

`setup:server` 会优先在 `web-flowlens/.venv` 创建项目专用 Python 环境并安装依赖。若当前网络无法访问 PyPI，但本机已有兼容的 FastAPI 运行库，启动器会安全回退到该 Python 环境。

## 开发

```powershell
npm run dev
```

一个命令会同时启动：

- Web：`http://127.0.0.1:5173`
- API：`http://127.0.0.1:8000/api`
- WebSocket：`ws://127.0.0.1:8000/socket`

Vite 会把 `/api` 与 `/socket` 同源转发到内置服务。

如需分别启动：

```powershell
npm run dev:server
npm run dev:web
```

## 生产方式

```powershell
npm run build
npm start
```

FastAPI 会直接托管 `dist`，Web、API 与 WebSocket 共用 `http://127.0.0.1:8000`，无需配置 CORS 或额外静态服务器。

## 提交前验证

```powershell
npm run typecheck
npm run test:server
npm run verify
```

`verify` 会执行前端类型检查与生产构建，再运行内置服务的单元测试。

## 桌面可执行程序

首次准备打包环境：

```powershell
npm run setup:desktop
```

构建当前操作系统的桌面程序：

```powershell
npm run package:desktop
```

打包脚本会先重新构建前端，然后把 React 页面、FastAPI 服务和桌面 WebView 壳一起打入产物：

- Windows：`release/FlowLens.exe`，可直接双击运行，不要求目标电脑安装 Node.js 或 Python；目标电脑需要 Microsoft Edge WebView2 Runtime（Windows 10/11 通常已内置）。
- macOS：`release/FlowLens.app`，使用系统 WKWebView；分发给其他电脑前建议再做代码签名和公证。

PyInstaller 不能跨操作系统生成目标程序：Windows 版本需在 Windows 构建，macOS 版本需在 macOS 构建；Intel 与 Apple Silicon 也建议分别在对应架构构建。桌面窗口关闭时，随应用启动的本机 FastAPI 服务会一并退出。

## AI Agent 接入协议

初始化时先授权工作文件夹，再选择绑定已有 AI 对话或准备新对话。新对话应先和 AI 商量接下来要推进什么，再发送绑定指令。AI 写入文件确认后线程才算绑定成功。

初始化观察点默认不分配；用户需要在地图中把它们分配给具体对话线程。分配会生成一条同步指令，需发回原对话以重新读取最新 `node_id`。新开 AI 对话时必须创建新工作线程。

服务只在该目录中创建或读取：

```text
.flowlens/
├─ SKILL.md
├─ connections/<thread_id>.json
└─ threads/<thread_id>/
   ├─ SKILL.md
   ├─ context.md
   ├─ progress.json
   ├─ events.jsonl
   ├─ artifacts.json
   ├─ bootstrap-request.json
   └─ bootstrap-result.json  # 第一次初始化时由 AI Agent 创建
```

Watcher 只读取各工作线程的 `progress.json`，不会扫描源码。普通文件更新用于显示线程最后活动；只有带有已分配 `node_id` 且满足明确触发条件的 `attention_events` 才会成为观察线索。无效事件会显示协议诊断。完整流程和 JSON 约定见 [系统说明](./系统说明.md)。

## 可选环境变量

- `FLOWLENS_PYTHON`：指定 Python 3 可执行文件。
- `FLOWLENS_HOST`：内置服务监听地址，默认 `127.0.0.1`。
- `FLOWLENS_PORT`：内置服务端口，默认 `8000`。
- `FLOWLENS_SERVER_URL`：开发时 Vite 代理目标。
- `VITE_FLOWLENS_API_URL`：浏览器 API 地址，默认 `/api`。
- `VITE_FLOWLENS_WS_URL`：浏览器 WebSocket 地址，默认 `/socket`。
- `FLOWLENS_DESKTOP_DEBUG=1`：启用桌面 WebView 调试工具，仅用于本地开发。
