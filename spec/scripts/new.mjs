// 从 docs/templates 生成新的模块 / 功能专题 / 页面 / 章节 / 公共规则。
//   pnpm new module   <模块id> <模块名称> [顺序]
//   pnpm new feature  <模块id>/<专题id> <专题名称> [文档代码]   文档代码用于需求 ID，如 WF → PROJ-WF-001
//   pnpm new page     <文档>/<页面id> <页面名称>      文档 = 模块id 或 模块id/专题id
//   pnpm new section  <文档> overview|limits|source
//   pnpm new rule     <规则id> <规则名称> [归属模块id]
// 只创建文件、不覆盖已有文件；生成后按模板注释补充内容。新增页面后须在 requirements.yaml 登记需求 ID（会提示下一个可用 ID）。
import { existsSync, mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { config } from './config.mjs';

const root = fileURLToPath(new URL('../docs/', import.meta.url));
const tpl = (p) => readFileSync(path.join(root, 'templates', p), 'utf8');
const [kind, target, title = '', extra] = process.argv.slice(2);
const idRe = /^[a-z0-9]+(-[a-z0-9]+)*$/;
const today = new Intl.DateTimeFormat('sv-SE', { timeZone: config.site.timezone }).format(new Date());

function fail(msg) {
  console.error(`✗ ${msg}\n\n用法见 scripts/new.mjs 顶部注释或 docs/standards/prd-guide.md`);
  process.exit(1);
}
function write(rel, content) {
  const file = path.join(root, rel);
  if (existsSync(file)) fail(`已存在：docs/${rel}`);
  mkdirSync(path.dirname(file), { recursive: true });
  writeFileSync(file, content);
  console.log(`✓ docs/${rel}`);
}
const q = (s) => JSON.stringify(s);
const moduleCode = (m) => /^code:\s*(\S+)/m.exec(readFileSync(path.join(root, 'modules', m, 'module.yaml'), 'utf8'))?.[1];
/** 生成 requirements.yaml（需求 ID 登记）：docs/standards/requirement-metadata.md */
function writeRequirements(dir, moduleId, docId) {
  if (existsSync(path.join(root, dir, 'requirements.yaml'))) return;
  write(`${dir}/requirements.yaml`, tpl('feature/requirements.yaml').replace('doc_id: MOD-DOC', `doc_id: ${docId}`).replace('module_id: module-id', `module_id: ${moduleId}`).replaceAll('MOD-DOC-', `${docId}-`));
  console.log(`  文档 ID 为 ${docId}，需求 ID 形如 ${docId}-001。确认后不再修改。`);
}
function docDir(key) {
  const parts = key.split('/');
  if (!parts.every((p) => idRe.test(p)) || parts.length > 2) fail(`文档路径不合法：${key}（模块id 或 模块id/专题id，英文小写短横线）`);
  const dir = path.join('modules', key);
  const meta = parts.length === 1 ? 'module.yaml' : 'feature.yaml';
  if (!existsSync(path.join(root, dir, meta))) fail(`docs/${dir}/${meta} 不存在，请先创建${parts.length === 1 ? '模块' : '功能专题'}`);
  return dir;
}

if (!kind || !target) fail('缺少参数');
switch (kind) {
  case 'module': {
    if (!idRe.test(target)) fail(`模块 id 需为英文小写短横线：${target}`);
    if (!title) fail('缺少模块名称');
    const modulesDir = path.join(root, 'modules');
    const order = Number(extra) || (existsSync(modulesDir) ? readdirSync(modulesDir, { withFileTypes: true }).filter((d) => d.isDirectory()).length : 0) + 1;
    const code = target.replace(/[^a-z]/g, '').slice(0, 4).toUpperCase();
    write(`modules/${target}/module.yaml`, tpl('module/module.yaml').replace('name: 模块名称', `name: ${q(title)}`).replace(/order: 9 /, `order: ${order} `).replace('code: MOD ', `code: ${code} `));
    console.log(`  模块代码暂定为 ${code}（需求 ID 前缀），请经产品确认后再提交；提交后不可修改。`);
    write(`modules/${target}/changelog.yaml`, tpl('module/changelog.yaml'));
    break;
  }
  case 'feature': {
    const [m, f] = target.split('/');
    if (!f) fail('格式应为 <模块id>/<专题id>');
    docDir(m);
    if (!idRe.test(f)) fail(`专题 id 需为英文小写短横线：${f}`);
    if (!title) fail('缺少专题名称');
    const n = readdirSync(path.join(root, 'modules', m), { withFileTypes: true }).filter((d) => d.isDirectory() && existsSync(path.join(root, 'modules', m, d.name, 'feature.yaml'))).length + 1;
    write(`modules/${m}/${f}/feature.yaml`, tpl('feature/feature.yaml').replace('title: 专题名称', `title: ${q(title)}`).replace('titleHtml: 专题<em>名称</em>', `titleHtml: ${q(title)}`).replace(/^order: 1$/m, `order: ${n}`));
    write(`modules/${m}/${f}/changelog.yaml`, tpl('feature/changelog.yaml'));
    const docCode = (extra || f.replace(/[^a-z]/g, '')).toUpperCase().slice(0, 8);
    writeRequirements(`modules/${m}/${f}`, m, `${moduleCode(m) ?? 'MOD'}-${docCode}`);
    break;
  }
  case 'page': {
    const parts = target.split('/');
    const pageId = parts.pop();
    const dir = docDir(parts.join('/'));
    if (!idRe.test(pageId)) fail(`页面 id 需为英文小写短横线：${pageId}`);
    if (!title) fail('缺少页面名称');
    const pagesDir = path.join(root, dir, '02-pages');
    const existing = existsSync(pagesDir) ? readdirSync(pagesDir).filter((f) => /\.mdx?$/.test(f)) : [];
    if (existing.some((f) => f.replace(/^\d+-/, '').replace(/\.mdx?$/, '') === pageId)) fail(`页面已存在：${pageId}`);
    const order = existing.length + 1;
    const file = `02-pages/${String(order).padStart(2, '0')}-${pageId}.mdx`;
    write(`${dir}/${file}`, tpl('doc/02-pages/01-page.mdx').replace('title: 页面名称', `title: ${q(title)}`).replace(/^order: 1 /m, `order: ${order} `));
    const reqFile = path.join(root, dir, 'requirements.yaml');
    if (!existsSync(reqFile)) writeRequirements(dir, parts[0], `${moduleCode(parts[0]) ?? 'MOD'}-MAIN`);
    const reqText = readFileSync(reqFile, 'utf8');
    const docId = /^doc_id:\s*(\S+)/m.exec(reqText)[1];
    const used = [...reqText.replace(/^\s*#.*$/gm, '').matchAll(new RegExp(`${docId}-(\\d{3})\\b`, 'g'))].map((x) => Number(x[1]));
    const next = `${docId}-${String(Math.max(0, ...used) + 1).padStart(3, '0')}`;
    console.log(`\n  请在 docs/${dir}/requirements.yaml 的 requirements 中登记（否则 pnpm verify 不通过）：\n` +
      `  - requirement_id: ${next}\n    title: ${title}\n    kind: page\n    source: { file: ${file} }\n    prototypes: []`);
    break;
  }
  case 'section': {
    const map = { overview: '01-overview.mdx', limits: '03-limits.mdx', source: '04-source.mdx' };
    const file = map[title];
    if (!file) fail('章节应为 overview / limits / source');
    write(`${docDir(target)}/${file}`, tpl(`doc/${file}`));
    if (!target.includes('/')) writeRequirements(docDir(target), target, `${moduleCode(target) ?? 'MOD'}-MAIN`);
    break;
  }
  case 'rule': {
    if (!idRe.test(target)) fail(`规则 id 需为英文小写短横线：${target}`);
    if (!title) fail('缺少规则名称');
    let body = tpl('rule.md').replace('title: 规则名称', `title: ${q(title)}`).replace(/updated: .*/, `updated: ${today}`);
    body = extra ? body.replace(/owner: \S+/, `owner: ${extra}`) : body.replace(/^owner: .*\n/m, '');
    write(`rules/${target}.md`, body);
    break;
  }
  default:
    fail(`未知类型：${kind}`);
}
