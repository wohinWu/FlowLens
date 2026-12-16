# 栖点 · FlowLens Perch

独立的 Godot 4.5.1 标准版项目，使用 GDScript 和兼容渲染器。打开本目录的 `project.godot`，无需 Unity、Node、Python 或 .NET。Git 分支为 `codex/perch-godot`。旧版 Web 和 Unity 工程均可独立运行。

## 本机试玩

Windows 双击 `start.cmd`。它查找环境变量 `GODOT4` 指定的程序、本机 `D:\Godot\Godot_v4.5.1-stable_win64.exe` 或 PATH 中的 Godot。首次运行会导入美术资源。也可在 [Godot 4.5.1 标准版](https://godotengine.org/download/archive/4.5.1-stable/) 中导入工程，关闭游戏嵌入后按 F5，以便预览独立的透明桌面窗口。

macOS 将 Godot.app 放入 Applications 后可从本目录运行以下命令。

```sh
/Applications/Godot.app/Contents/MacOS/Godot --headless --path . --import
/Applications/Godot.app/Contents/MacOS/Godot --path .
```

## 第一次观察

1. 初次打开时，右下角有一只翠鸟。拖动圆窗可移动桌宠。悬停显示按钮，右键可切换置顶或退出。
2. 单击镜头，在放大的场景里按住鼠标拖动，把鸟的身体放到中心。滚轮或滑杆调整焦距，准星变绿后按快门或回车。也可用方向键取景。
3. 在手记里填写进展和下次从哪里继续。选择「贴入巢记」保存，或重拍。按 Esc 收起，未确认的候选保留，未保存的临时编辑不会保留。
4. 悬停点「巢记」或按 J。可以关联项目、回看六边形工作节点、查看待发现列表、主动拍摄。关联项目后可以从节点打开原项目目录。
5. 图鉴与成就为所有项目共享。点击已收集的鸟可回到最近一次对应记录。「生境」决定下一次新发现，已出现的鸟留在原地。每处有三种鸟，有未收录物种时有 65% 的机会优先从它们中选，其他时候从该生境全部鸟中选择。没有倒计时、断签或过期。

## 本地观察和数据边界

在巢记中关联一个自己信任的本地项目根目录。后台逐个轮询已关联项目，一轮结束后间隔约 15 秒。不会写入项目，不上传数据，不读取其他 AI 客户端的私有对话。外部 Agent 需要主动提供结构化进展。当前版本没有独立大模型，不推断任务是否真的完成。

- **Git** 需要本机有 Git。首次关联只取最新一条提交。此后读取当前分支最近 100 条第一父提交，找不到上次位置时仅取最新一条。Git 提交只作为候选，用户可略过。
- **Agent** 兼容已有的 `.flowlens/threads/<线程名>/progress.json` 中的 `attention_events`。同一项目内按线程名与稳定的事件 ID 去重。无须启动旧版。只读取 2 MB 以内的 JSON。可请 Agent 完成有意义的阶段后更新这个文件，保留既有事件，每个新节点使用新的 ID。以下是最小示例。

```json
{
  "attention_events": [
    {
      "event_id": "map-001",
      "title": "地图的拖拽和自动布局已完成",
      "summary": "已通过小规模测试，还没覆盖大图。",
      "next_action": "用 50 个节点复测布局。",
      "evidence": ["tests/layout.gd"]
    }
  ]
}
```

- **本地存档** 位于 Godot 的 `user://journal.json`，旁边有一份上一版备份。Windows 通常在 `%APPDATA%\Godot\app_userdata\FlowLens Perch`，macOS 通常在 `~/Library/Application Support/Godot/app_userdata/FlowLens Perch`。记录包括项目路径、候选事件、用户手记、物种、拍摄构图和时间。照片依照取景坐标与矢量插画重绘，不截取桌面，也不保存独立照片文件。美术更新可能改变旧照片的外观。
- 一个项目可以暂时没有 Git 或 Agent，仍可手动记录。关闭应用后不会常驻后台服务。移除项目、跨设备同步与直达原 AI 对话尚未实现。

## 开发与验证

- `main.tscn`、`main.gd` 管理原生窗口、拍摄流程和手册。
- `lens.gd`、`lens.gdshader` 实现圆形遮罩、鸟的轻微动作、水面反光和调焦。背景与鸟分别在 `art/` 中，可单独替换 SVG。
- `fieldbook.gd` 管理本地存档、候选、Git 与 Agent 进展、收集和成就。
- `tests/smoke.gd` 验证取景、调焦、重拍、入册、读档、项目隔离、后台发现和事件去重。测试存档与预览图仅写在忽略目录 `.local/`。

在本目录运行，以下命令中的 `godot` 指标准版可执行文件，Windows 推荐用同目录的 `_console.exe` 查看日志。

```sh
godot --headless --path . --import
godot --headless --path . --quit-after 240 -- --check
godot --path . --quit-after 240 -- --check
```

成功时日志中应有 `PERCH CHECK: 0 failures` 且没有脚本错误。无界面测试模拟鼠标点击、拖动和滚轮。窗口测试使用同样的取景和调焦事件，通过按钮信号触发快门和入册，输出渲染预览。

## 导出

`export_presets.cfg` 提供 Windows x86_64 和 macOS Universal 两个开发预设。安装对应版本的 Godot 导出模板，创建 `builds/windows`、`builds/macos` 后从编辑器导出。未提供已签名或公证的发布包。macOS 仍需实机检查透明圆窗、置顶、Retina 缩放、文件夹权限和 Git 可用性。
