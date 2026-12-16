// Agent 规则与 skill 的同步 / 安装工具。
//
//   pnpm agents list                 列出需求库自带的 skill
//   pnpm agents sync                 把 .agents/skills/spec-* 复制到 .claude/skills/（独立仓库形态使用）
//   pnpm agents check                检查 .claude/skills/ 与 .agents/skills/ 是否一致（pnpm verify 会执行）
//   pnpm agents install [--root <项目根目录>]
//                                    嵌入形态使用：把 skill 安装到项目根目录的 .agents/skills/ 与 .claude/skills/，
//                                    并在项目根目录的 AGENTS.md、CLAUDE.md 写入指向需求库的说明段落（可重复执行）
//
// 约定：.agents/skills/ 是唯一来源（Codex 读取）；.claude/skills/ 是复制品（Claude Code 读取），不要直接改。
// 不用符号链接：Windows 上的 Git 默认不保留符号链接。
import { cpSync, existsSync, mkdirSync, readFileSync, readdirSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import path from 'node:path';
import { ROOT } from './config.mjs';

const PREFIX = 'spec-';
const SRC = path.join(ROOT, '.agents', 'skills');
const START_MARK = '<!-- spec-hub:start';
const START = `${START_MARK}（由 pnpm agents install 生成；重新执行会覆盖本段，不要手改） -->`;
const END = '<!-- spec-hub:end -->';

const fail = (msg) => {
  console.error(`✗ ${msg}`);
  process.exit(1);
};
const skills = () => {
  if (!existsSync(SRC)) fail(`找不到 ${path.relative(process.cwd(), SRC) || SRC}`);
  return readdirSync(SRC).filter((n) => n.startsWith(PREFIX) && existsSync(path.join(SRC, n, 'SKILL.md'))).sort();
};
const files = (dir) => {
  const out = [];
  (function walk(d) {
    for (const n of readdirSync(d)) {
      const f = path.join(d, n);
      if (statSync(f).isDirectory()) walk(f);
      else out.push(path.relative(dir, f));
    }
  })(dir);
  return out.sort();
};
const norm = (f) => readFileSync(f, 'utf8').replace(/\r\n/g, '\n');
const description = (name) => {
  const m = /^description:\s*(.+)$/m.exec(norm(path.join(SRC, name, 'SKILL.md')));
  return m ? m[1].replace(/^["']|["']$/g, '') : '';
};

/** 把全部 spec-* skill 复制到 dest（覆盖同名目录）。不删除、不改动其他 skill。 */
function copySkills(dest) {
  mkdirSync(dest, { recursive: true });
  const names = skills();
  // 不认识的 spec-* 目录可能是用户自己写的 skill：只提示，不删除
  for (const other of readdirSync(dest).filter((n) => n.startsWith(PREFIX) && !names.includes(n)))
    console.log(`  ! ${path.join(dest, other)} 不在需求库自带的 skill 中，已保留；如是旧版遗留可手动删除`);
  for (const n of names) {
    rmSync(path.join(dest, n), { recursive: true, force: true });
    cpSync(path.join(SRC, n), path.join(dest, n), { recursive: true });
  }
  console.log(`✓ ${names.length} 个 skill → ${dest}`);
}

/** 在 file 中写入或替换受管段落 */
function upsertBlock(file, body) {
  const block = `${START}\n${body.trim()}\n${END}`;
  const text = existsSync(file) ? readFileSync(file, 'utf8') : '';
  const s = text.indexOf(START_MARK);
  const e = text.indexOf(END);
  const next = s >= 0 && e > s ? text.slice(0, s) + block + text.slice(e + END.length) : `${text}${text && !text.endsWith('\n') ? '\n' : ''}${text ? '\n' : ''}${block}\n`;
  writeFileSync(file, next);
  console.log(`✓ ${file}`);
}

const argv = process.argv.slice(2);
const cmd = argv.shift();
switch (cmd) {
  case 'list': {
    for (const n of skills()) console.log(`- ${n}：${description(n)}`);
    break;
  }
  case 'sync': {
    copySkills(path.join(ROOT, '.claude', 'skills'));
    break;
  }
  case 'check': {
    const dest = path.join(ROOT, '.claude', 'skills');
    if (!existsSync(dest)) {
      console.log('（没有 .claude/skills/，跳过 skill 一致性检查）');
      break;
    }
    const problems = [];
    for (const n of skills()) {
      const a = path.join(SRC, n);
      const b = path.join(dest, n);
      if (!existsSync(b)) {
        problems.push(`.claude/skills/${n} 缺失`);
        continue;
      }
      const fa = files(a);
      const fb = files(b);
      for (const f of new Set([...fa, ...fb])) {
        if (!fa.includes(f)) problems.push(`.claude/skills/${n}/${f} 多余`);
        else if (!fb.includes(f)) problems.push(`.claude/skills/${n}/${f} 缺失`);
        else if (norm(path.join(a, f)) !== norm(path.join(b, f))) problems.push(`.claude/skills/${n}/${f} 与 .agents/skills 不一致`);
      }
    }
    for (const n of readdirSync(dest).filter((x) => x.startsWith(PREFIX) && !skills().includes(x))) problems.push(`.claude/skills/${n} 在 .agents/skills 中不存在`);
    if (problems.length) fail(`skill 副本不一致（.agents/skills 是唯一来源，改完后执行 pnpm agents sync）：\n  ${problems.join('\n  ')}`);
    console.log(`skill 一致性检查通过：${skills().length} 个。`);
    break;
  }
  case 'install': {
    const i = argv.indexOf('--root');
    let root = i >= 0 ? argv[i + 1] : null;
    if (!root) {
      try {
        root = execFileSync('git', ['rev-parse', '--show-toplevel'], { cwd: ROOT, encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).trim();
      } catch {
        root = path.dirname(path.resolve(ROOT));
      }
    }
    root = path.resolve(root);
    const specDir = path.relative(root, path.resolve(ROOT)).split(path.sep).join('/');
    if (!specDir) fail('需求库就在项目根目录（独立仓库形态），不需要 install，用 pnpm agents sync 即可');
    if (specDir.startsWith('..')) fail(`--root ${root} 不是需求库的上级目录`);
    console.log(`项目根目录：${root}\n需求库目录：${specDir}/\n`);
    copySkills(path.join(root, '.agents', 'skills'));
    copySkills(path.join(root, '.claude', 'skills'));
    // 根目录说明每次会话都会加载：只列 skill 的简短用途（描述的第一个分句）
    const list = skills().map((n) => `  - \`${n}\`：${description(n).split(/[：。，]/)[0]}`).join('\n');
    const body = `## 需求库（Spec Hub）

本项目的需求文档、需求 ID、HTML 原型和开发验收记录在 \`${specDir}/\`（含 \`spec.config.yaml\`）。
处理需求，或按需求 ID 开发、验收之前，先读 \`${specDir}/AGENTS.md\` 并遵守其中的规则。

- 需求工具在需求库目录执行：\`pnpm --dir ${specDir} spec show <需求ID>\`、\`pnpm --dir ${specDir} verify\`
- 只写已确认的需求；需要业务决定时在聊天中提问，不自行编造
- 需求库自带的 skill（已安装到本项目的 .agents/skills 与 .claude/skills）：
${list}`;
    upsertBlock(path.join(root, 'AGENTS.md'), body);
    // Claude Code 读取 spec/ 下的文件时会自动加载 spec/CLAUDE.md（其中 @AGENTS.md 引入完整规则），根目录只放指引
    upsertBlock(path.join(root, 'CLAUDE.md'), body);
    console.log('\n完成。需求库 skill 更新后重新执行本命令即可覆盖。');
    break;
  }
  default:
    console.log(readFileSync(new URL(import.meta.url), 'utf8').split('\n').slice(0, 12).map((l) => l.replace(/^\/\/ ?/, '')).join('\n'));
    if (cmd) process.exit(1);
}
