// 需求元数据工具：Agent 与维护者通过需求 ID 定位 PRD、原型、规则与验收标准。
// 规范：docs/standards/requirement-metadata.md、docs/standards/agent-guide.md
//
//   pnpm spec show <需求ID|验收用例ID|文档ID|原型路径> [--target <实现目标>] [--at <commit>] [--json]
//        需求上下文包：PRD 位置、上下文章节、规则、UX/UI 规范、原型、验收标准、版本状态、关联影响与前置检查
//   pnpm spec list [模块id|文档ID] [--target <实现目标>]   列出已登记的需求 ID 与各实现目标的状态
//   pnpm spec targets                        列出 spec.config.yaml 中登记的实现目标（代码仓库 / 版本）
//   pnpm spec lint [--base <ref>]            校验 ID 唯一、格式、引用、验收表覆盖、原型关联；已提交 ID 不得删除（默认对比 HEAD）
//   pnpm spec diff <from> [<to>]             两个提交之间内容发生变化的需求（<to> 缺省为当前工作区）
//   pnpm spec impact [--tasks <目录>]...      检查开发任务记录的 spec_commit 之后，其需求是否已更新
//
// 只读工具：不会修改任何需求文件，也不会改变 implementation_status。
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { IMPLEMENTATION_TARGETS, diff, impact, lint, list, show } from './spec-lib.mjs';
import { ACCEPTANCE_MODES, ROOT, config } from './config.mjs';

// ───────────────────────────── 入口 ─────────────────────────────
const argv = process.argv.slice(2);
const cmd = argv.shift();
const opt = (name) => {
  const i = argv.indexOf(name);
  if (i < 0) return null;
  const v = argv[i + 1];
  argv.splice(i, 2);
  return v;
};
const flag = (name) => {
  const i = argv.indexOf(name);
  if (i < 0) return false;
  argv.splice(i, 1);
  return true;
};
const targetOption = () => {
  if (!argv.includes('--target')) return undefined;
  const target = opt('--target');
  if (!IMPLEMENTATION_TARGETS.includes(target)) {
    console.error(`✗ --target 必须为 ${IMPLEMENTATION_TARGETS.join(' 或 ')}`);
    process.exit(1);
  }
  return target;
};
switch (cmd) {
  case 'show': {
    const implementationTarget = targetOption();
    const at = opt('--at');
    const json = flag('--json');
    show(argv[0], { at, json, implementationTarget });
    break;
  }
  case 'list': {
    const target = targetOption();
    list(argv[0], target);
    break;
  }
  case 'lint':
    lint({ base: opt('--base') });
    break;
  case 'targets': {
    console.log(`需求库根目录：${ROOT}\n形态：${config.layout === 'embedded' ? '嵌入项目（embedded）' : '独立仓库（standalone）'}\n`);
    console.log('| 实现目标 | 名称 | 代码位置 | 验收方式 | 说明 |\n| --- | --- | --- | --- | --- |');
    for (const t of config.targets) {
      const where = [t.path && `本地 ${t.path}`, t.repo, t.branch && `分支 ${t.branch}`].filter(Boolean).join('；') || '—';
      console.log(`| ${t.id} | ${t.name} | ${where} | ${t.acceptance}：${ACCEPTANCE_MODES[t.acceptance]} | ${t.note || ''} |`);
    }
    break;
  }
  case 'diff':
    diff(argv[0], argv[1]);
    break;
  case 'impact': {
    const dirs = [];
    let d;
    while ((d = opt('--tasks'))) dirs.push(d);
    impact(dirs);
    break;
  }
  default:
    console.log(readFileSync(fileURLToPath(import.meta.url), 'utf8').split('\n').slice(0, 12).map((l) => l.replace(/^\/\/ ?/, '')).join('\n'));
    if (cmd) process.exit(1);
}
