# 把需求库放进已有项目（嵌入形态）

适合个人项目或小团队：需求和代码放在同一个仓库，Agent 开发时两边都看得到，一次提交可以同时包含需求变更和代码变更。

```
my-app/                 ← 项目根目录（Git 仓库）
├── AGENTS.md           ← pnpm agents install 写入一段「需求库在 spec/」的说明
├── CLAUDE.md           ← 同上
├── .agents/skills/     ← spec-* skill（Codex 读取）
├── .claude/skills/     ← spec-* skill（Claude Code 读取）
├── .github/workflows/  ← 从 spec/.github/workflows/ 复制过来，SPEC_DIR 改为 spec
├── src/ …              ← 你的代码
└── spec/               ← 需求库（本模板）
    ├── spec.config.yaml   layout: embedded，targets 的 path 写 ..
    ├── AGENTS.md          需求库的完整规则
    └── docs/ public/ delivery/ …
```

## 步骤

1. **复制模板到 `spec/`**，不要带模板自己的 `.git/`、`node_modules/`、`dist/`。

2. **改配置** `spec/spec.config.yaml`：
   ```yaml
   layout: embedded
   targets:
     - id: app
       name: 主应用
       path: ..          # 代码就在上一级
       acceptance: fix
   ```

3. **安装依赖**（在 `spec/` 里）：
   ```bash
   cd spec
   corepack enable
   pnpm install --frozen-lockfile
   pnpm dev
   ```
   项目根目录本身是 **pnpm 工作区**（有 `pnpm-workspace.yaml`）时，pnpm 可能会把 `spec/` 当成工作区的一部分处理。推荐二选一：把 `spec` 加进 `pnpm-workspace.yaml` 的 `packages`，统一在根目录安装；或者在 `spec/` 里用 `pnpm install --ignore-workspace` 单独安装。具体行为与 pnpm 版本有关，装好后用 `pnpm --dir spec verify` 确认。

4. **安装 Agent 说明和 skill 到项目根目录**：
   ```bash
   pnpm agents install        # 在 spec/ 里执行，自动找到 Git 根目录；也可 --root <路径>
   ```
   它会：
   - 把 9 个 `spec-*` skill 复制到根目录的 `.agents/skills/` 和 `.claude/skills/`。你自己的其他 skill 不受影响。
   - 在根目录 `AGENTS.md`、`CLAUDE.md` 末尾写入一段带标记的说明。重复执行只替换这一段，不改你原有的内容。

   之后可以删掉 `spec/.claude/`，避免 Claude Code 在子目录里再发现一份重复的 skill。`pnpm verify` 在没有 `spec/.claude/` 时会跳过一致性检查。

5. **CI 工作流**：把 `spec/.github/workflows/*.yml` 复制到根目录 `.github/workflows/`，两个文件里的 `SPEC_DIR: .` 改为 `SPEC_DIR: spec`，然后删掉 `spec/.github/`。GitHub 只读根目录的工作流。

6. **部署**：Vercel 把 Root Directory 设为 `spec`；GitHub Pages 见 [deploy.md](deploy.md)。

7. **提交**：`spec/.gitignore` 已经忽略 `node_modules/`、`dist/`。

## 日常

在项目根目录就能操作需求库：

```bash
pnpm --dir spec dev
pnpm --dir spec spec show EX-MAIN-002
pnpm --dir spec verify
```

在 Agent 里正常说话即可，例如「实现 EX-MAIN-002」。根目录的说明会告诉 Agent 需求库在 `spec/`，skill 会自动找到需求库根目录（含 `spec.config.yaml` 的目录）。

**改了 skill 以后**：在 `spec/.agents/skills/` 修改，然后在 `spec/` 里重新执行 `pnpm agents install`。

## 为什么基线不会被代码提交干扰

开发任务记录的 `spec_commit` 是整个仓库的提交号。之后的代码提交也会改变 HEAD，但 `pnpm spec impact` 只比较需求内容（`spec/docs`、`spec/public` 中与该需求相关的部分），所以代码提交不会让任务被误判为「需求已变化」。
