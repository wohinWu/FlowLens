import { spawnSync } from "node:child_process";
import { existsSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const projectDir = path.resolve(scriptDir, "..");
const mode = process.argv[2] || "build";
const venvPython = process.platform === "win32"
  ? path.join(projectDir, ".venv", "Scripts", "python.exe")
  : path.join(projectDir, ".venv", "bin", "python");

function run(command, args) {
  const result = spawnSync(command, args, {
    cwd: projectDir,
    stdio: "inherit",
    windowsHide: true,
  });
  if (result.error) throw result.error;
  if (result.status !== 0) process.exit(result.status ?? 1);
}

if (!existsSync(venvPython)) {
  throw new Error("尚未创建 .venv，请先运行 npm run setup:server。");
}

if (mode === "install") {
  run(venvPython, ["-m", "pip", "install", "-r", "desktop/requirements.txt"]);
} else if (mode === "build") {
  const check = spawnSync(
    venvPython,
    ["-c", "import PyInstaller, webview"],
    { cwd: projectDir, windowsHide: true },
  );
  if (check.status !== 0) {
    throw new Error("桌面打包依赖未安装，请先运行 npm run setup:desktop。");
  }
  run(venvPython, [
    "-m", "PyInstaller",
    "--noconfirm",
    "--clean",
    "--distpath", "release",
    "--workpath", "build/desktop",
    "desktop/FlowLens.spec",
  ]);
} else {
  throw new Error(`未知桌面构建模式：${mode}`);
}
