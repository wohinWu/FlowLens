import { spawn, spawnSync } from "node:child_process";
import { existsSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const scriptDir = path.dirname(fileURLToPath(import.meta.url));
const projectDir = path.resolve(scriptDir, "..");
const mode = process.argv[2] || "dev";
const venvPython =
  process.platform === "win32"
    ? path.join(projectDir, ".venv", "Scripts", "python.exe")
    : path.join(projectDir, ".venv", "bin", "python");

function pythonCandidates(includeVenv = true) {
  const candidates = [];
  if (process.env.FLOWLENS_PYTHON) {
    candidates.push([process.env.FLOWLENS_PYTHON, []]);
  }
  if (includeVenv && existsSync(venvPython)) {
    candidates.push([venvPython, []]);
  }
  if (process.platform === "win32") {
    candidates.push(["py", ["-3"]], ["python", []]);
  } else {
    candidates.push(["python3", []], ["python", []]);
  }
  return candidates;
}

function findPython(includeVenv = true) {
  for (const [command, prefix] of pythonCandidates(includeVenv)) {
    const result = spawnSync(
      command,
      [...prefix, "-c", "import sys; print(sys.executable)"],
      { cwd: projectDir, encoding: "utf8", windowsHide: true },
    );
    if (result.status === 0) return { command, prefix };
  }
  throw new Error(
    "未找到可用的 Python 3。请安装 Python 3.11+，或设置 FLOWLENS_PYTHON。",
  );
}

function hasServerDependencies(python) {
  const result = spawnSync(
    python.command,
    [
      ...python.prefix,
      "-c",
      "import fastapi, pydantic, uvicorn",
    ],
    { cwd: projectDir, windowsHide: true },
  );
  return result.status === 0;
}

function findRuntimePython() {
  for (const [command, prefix] of pythonCandidates(true)) {
    const python = { command, prefix };
    const available = spawnSync(
      command,
      [...prefix, "-c", "import sys"],
      { cwd: projectDir, windowsHide: true },
    );
    if (available.status === 0 && hasServerDependencies(python)) {
      return python;
    }
  }
  throw new Error(
    "内置服务依赖尚未安装。请先运行 npm run setup:server。",
  );
}

function spawnPython(python, args, options = {}) {
  return spawn(python.command, [...python.prefix, ...args], {
    cwd: projectDir,
    stdio: "inherit",
    windowsHide: true,
    ...options,
  });
}

function waitFor(child) {
  return new Promise((resolve, reject) => {
    child.once("error", reject);
    child.once("exit", (code) => resolve(code ?? 1));
  });
}

async function installServer() {
  if (!existsSync(venvPython)) {
    const bootstrap = findPython(false);
    console.log("正在创建本项目专用的 Python 环境…");
    const createCode = await waitFor(
      spawnPython(bootstrap, [
        "-m",
        "venv",
        "--system-site-packages",
        ".venv",
      ]),
    );
    if (createCode !== 0) process.exit(createCode);
  }
  const python = { command: venvPython, prefix: [] };
  if (hasServerDependencies(python)) {
    console.log("FlowLens 本地服务依赖已经就绪。");
    process.exit(0);
  }
  console.log("正在安装 FlowLens 本地服务依赖…");
  const installCode = await waitFor(
    spawnPython(python, [
      "-m",
      "pip",
      "install",
      "-r",
      "server/requirements.txt",
    ]),
  );
  if (installCode !== 0) {
    try {
      const fallback = findRuntimePython();
      console.log(
        `下载暂不可用，将使用兼容的本机 Python：${fallback.command}`,
      );
      process.exit(0);
    } catch {
      process.exit(installCode);
    }
  }
  process.exit(installCode);
}

function serverArgs() {
  return [
    "-m",
    "uvicorn",
    "server.main:app",
    "--host",
    process.env.FLOWLENS_HOST || "127.0.0.1",
    "--port",
    process.env.FLOWLENS_PORT || "8000",
  ];
}

function startSingleServer(requireBuild) {
  if (
    requireBuild &&
    !existsSync(path.join(projectDir, "dist", "index.html"))
  ) {
    throw new Error("尚未生成 Web 构建，请先运行 npm run build。");
  }
  const python = findRuntimePython();
  const server = spawnPython(python, serverArgs());
  server.once("exit", (code) => process.exit(code ?? 1));
}

function startDevelopment() {
  const python = findRuntimePython();
  const viteEntry = path.join(
    projectDir,
    "node_modules",
    "vite",
    "bin",
    "vite.js",
  );
  if (!existsSync(viteEntry)) {
    throw new Error("前端依赖尚未安装。请先运行 npm install。");
  }

  const server = spawnPython(python, serverArgs());
  const web = spawn(process.execPath, [viteEntry, "--host", "127.0.0.1"], {
    cwd: projectDir,
    stdio: "inherit",
    windowsHide: true,
    env: {
      ...process.env,
      FLOWLENS_SERVER_URL:
        process.env.FLOWLENS_SERVER_URL ||
        `http://127.0.0.1:${process.env.FLOWLENS_PORT || "8000"}`,
    },
  });
  const children = [server, web];
  let stopping = false;

  const stop = (exitCode = 0) => {
    if (stopping) return;
    stopping = true;
    for (const child of children) {
      if (!child.killed) child.kill("SIGTERM");
    }
    setTimeout(() => process.exit(exitCode), 800);
  };
  process.on("SIGINT", () => stop(0));
  process.on("SIGTERM", () => stop(0));
  for (const child of children) {
    child.once("error", (error) => {
      console.error(error.message);
      stop(1);
    });
    child.once("exit", (code) => {
      if (!stopping) stop(code ?? 1);
    });
  }
}

async function testServer() {
  const python = findRuntimePython();
  const code = await waitFor(
    spawnPython(python, [
      "-m",
      "unittest",
      "server.test_folder_picker",
      "server.test_v3_protocol",
      "-v",
    ]),
  );
  process.exit(code);
}

try {
  if (mode === "install") {
    await installServer();
  } else if (mode === "server") {
    startSingleServer(false);
  } else if (mode === "start") {
    startSingleServer(true);
  } else if (mode === "dev") {
    startDevelopment();
  } else if (mode === "test") {
    await testServer();
  } else {
    throw new Error(`未知运行模式：${mode}`);
  }
} catch (error) {
  console.error(error instanceof Error ? error.message : String(error));
  process.exit(1);
}
