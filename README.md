# FlowLens · 栖点

一款以观鸟为主题的轻量人机协作桌宠。离开 AI 对话去做别的事时，桌面上的望远镜会留意项目进展。回来后，你可以挑一条值得记住的进展，取景、调焦、拍照，顺手留下下次从哪里继续。

<p align="center">
  <img src="./spec/public/assets/telescope/perch.png" alt="悬停时展开操作的桌面望远镜" width="205">
  <img src="./spec/public/assets/journal/report.png" alt="拍摄后记录工作进展和下一步的手记" width="450">
</p>

**当前开发入口**　[Godot 桌面版](godot-perch/README.md) · [Spec Hub 需求库](spec/README.md) · [交互规范](spec/docs/standards/ui-ux.md) · [开发任务与验收记录](spec/delivery/tasks/)

当前原型可以读取本地 Git 提交和 Agent 主动写入的进展文件，也支持手动记录。它不会自动读取其他 AI 工具的私有对话。Windows 已完成原型测试，macOS 已配置导出预设，仍需实机验证。

## 换设备继续开发

**先确认要接着做的分支和最后一次提交。** `main` 包含 Godot 和需求库。尚未合并的工作要在两台设备上使用同一个远端分支。只在本机提交、暂存或执行 `git stash`，另一台设备都看不到。

### 新设备首次准备

安装 Git 和 Git LFS。旧版 Unity 的字体资源使用 LFS。以下命令在 PowerShell 和 macOS 终端中通用，后续命令都从仓库根目录执行。

```sh
git lfs install
git clone https://github.com/wohinWu/FlowLens.git
cd FlowLens
git branch -avv
```

| 要做的事 | 需要准备 | 入口 |
| --- | --- | --- |
| 运行或修改桌宠 | [Godot 4.5.1 标准版](https://godotengine.org/download/archive/4.5.1-stable/)，使用 GDScript | 导入 [project.godot](godot-perch/project.godot)，关闭游戏嵌入后按 F5 |
| 查阅或修改需求正文 | Markdown / MDX 编辑器 | [模块文档](spec/docs/modules/) · [公共规则](spec/docs/rules/) |
| 预览和校验需求站 | Node.js ≥ 22.12、pnpm 10.32.1 | [spec/package.json](spec/package.json) · [需求库指南](spec/README.md) |
| 使用 Codex 或 Claude Code | 在仓库根目录打开项目 | [AGENTS.md](AGENTS.md) · [CLAUDE.md](CLAUDE.md)，项目工作流已随 Git 提交 |

### 离开当前设备前

先用 `git status -sb` 和 `git branch -vv` 检查改动、当前分支和上游。若从主线开始一项新工作，可用 `git fetch origin` 和 `git switch --no-track -c codex/lens-focus origin/main` 创建开发分支。下文以 `codex/lens-focus` 为例，请换成实际分支名。

在开发分支上，先在 [任务记录](spec/delivery/tasks/) 留下需求 ID、已完成的部分、验证结果和下一步。用 `git add` 暂存本次相关文件，再检查并推送。例如只改了镜头逻辑时，执行 `git add -- godot-perch/lens.gd`。

```sh
git status -sb
git diff --cached --stat
git commit -m "TL-MAIN-005 调整取景反馈并记录验证结果"
git push -u origin HEAD
git log -1 --oneline
```

`git push -u origin HEAD` 会将当前分支推送到远端同名分支并设置上游。**如果当前是 `main`，这会直接更新主线。** 推送前核对分支名，尤其是本地分支与上游名称不同时。

### 在另一台设备接手

```sh
git status -sb
git fetch origin --prune
git branch -avv
```

先保存本地未提交的改动，再按情况选择一条路径。

| 要接续的工作 | 操作 |
| --- | --- |
| 已合并到主线 | `git switch main`，再执行 `git pull --ff-only origin main` |
| 该开发分支在这台机器上还没有 | `git switch --track origin/codex/lens-focus` |
| 已有同名本地开发分支 | `git switch codex/lens-focus`，再执行 `git pull --ff-only origin codex/lens-focus` |

用 `git log -1 --oneline` 对照上一台设备的提交号。若快进失败，用 `git status -sb` 和 `git log --oneline --graph --decorate --all -12` 查看两端各自的提交，先保留双方工作。切换设备不会自动带上聊天上下文，接下来可直接读任务记录里的「下一步」。

## 运行与验证

### Godot 桌面版

Windows 可以双击 [godot-perch/start.cmd](godot-perch/start.cmd)。若编辑器装在其他目录，可设置 `GODOT4` 指向本机的 Godot 可执行文件，或直接用编辑器导入项目。

**Windows · PowerShell**　按本机位置替换第一行，测试时使用控制台程序查看日志。

```powershell
$godot = 'D:\Godot\Godot_v4.5.1-stable_win64_console.exe'
& $godot --headless --path godot-perch --import
& $godot --headless --path godot-perch --quit-after 240 -- --check
```

**macOS · Terminal**　以下假设 Godot.app 位于「应用程序」。

```sh
godot=/Applications/Godot.app/Contents/MacOS/Godot
"$godot" --headless --path godot-perch --import
"$godot" --headless --path godot-perch --quit-after 240 -- --check
```

成功时日志包含 `PERCH CHECK: 0 failures` 且无脚本错误。移除最后一条命令的 `--headless` 可检查窗口渲染，截图保存在 `godot-perch/.local/`。透明、置顶和拖动仍要在目标设备上实际体验。

### Spec Hub 需求站

先进入 `spec/`，让 Corepack 读取 [package.json](spec/package.json) 指定的 pnpm 版本。首次使用或锁文件有更新时安装依赖。Windows 也可以双击 [spec/start.cmd](spec/start.cmd)。

```sh
cd spec
pnpm install --frozen-lockfile
pnpm dev
```

打开 [本地需求站](http://127.0.0.1:4321/) 或 [需求索引](http://127.0.0.1:4321/requirements)。在另一个终端按编号查需求、查看变更影响、执行提交前校验。

```sh
cd spec
pnpm spec show TL-MAIN-005 --target godot
pnpm spec impact
pnpm verify
```

## 按模块找到需求与代码

| 模块 | 需求与验收 | 主要实现 |
| --- | --- | --- |
| TL 望远镜 | [桌面陪伴、取景与拍摄](spec/docs/modules/telescope/) | [镜头交互](godot-perch/lens.gd) · [着色器](godot-perch/lens.gdshader) |
| OB 观察来源 | [关联项目、候选进展](spec/docs/modules/observation/) | [来源读取、去重与存档](godot-perch/fieldbook.gd) |
| CL 收藏与成就 | [生境、图鉴与成就](spec/docs/modules/collection/) | [收藏逻辑](godot-perch/fieldbook.gd) · [美术资源](godot-perch/art/) |
| NJ 巢记 | [原型反馈](spec/docs/modules/journal/04-source.mdx)，功能暂留空 | [现有界面](godot-perch/main.gd) 仅供回看，待明确用途后再定义需求 |

需求变化先更新对应模块的正文、验收场景、`requirements.yaml` 和 `changelog.yaml`。开发任务记录需求基线 `spec_commit`，完成后按平台保留验收证据。详细流程见 [Agent 使用规范](spec/docs/standards/agent-guide.md)。

## 哪些数据会跟着 Git 走

| 随仓库同步 | 每台设备单独维护 |
| --- | --- |
| Godot 源码、SVG、导入配置、导出预设 | 编辑器、导出模板、`.godot/`、`.local/` 和构建产物 |
| 需求正文、用例、工作流、锁文件和已提交的任务记录 | Node.js、pnpm、`node_modules/`、站点构建产物和本机环境变量 |
| 用于文档的演示截图、测试代码 | 个人巢记、收藏、关联目录和项目中的 `.flowlens/` 进展文件 |

个人存档位于 Godot 的 `user://journal.json`，不会随代码同步。需要备份时先退出桌宠，保留两台设备各自的原件。存档含本机绝对路径，目前没有自动合并或跨系统路径转换。

- Windows 默认目录为 `%APPDATA%\Godot\app_userdata\FlowLens Perch\`
- macOS 默认目录为 `~/Library/Application Support/Godot/app_userdata/FlowLens Perch/`

## 历史原型

[Web 版](web-flowlens/README.md) 保留工作线程和本地协议实验，[Unity 版](FlowLens/场景搭建指引.md) 保留早期空间交互与观鸟场景，[Backend](Backend/) 为早期 Python 实验。开发当前 Godot 桌宠无需启动这些服务。
