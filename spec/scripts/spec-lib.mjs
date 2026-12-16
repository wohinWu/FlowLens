// 需求元数据库：解析 docs/modules/**/requirements.yaml，供命令行（scripts/spec.mjs）与站点（src/lib/requirements.ts）共用。
// 定位、标题、锚点规则只在这里实现一次，命令行与网页显示的结果保持一致。
//
// 命令用法见 scripts/spec.mjs。
// 只读工具：不会修改任何需求文件，也不会改变 implementation_status。
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import path from 'node:path';
import yaml from 'js-yaml';
import { ROOT, TARGET_IDS, config, targetName } from './config.mjs';

// 需求库根目录（含 spec.config.yaml）由 config.mjs 确定：独立仓库为仓库根目录，嵌入项目时为 spec/ 子目录。
// 站点地址用于输出可点击链接；未配置时只输出站内路径。
const SITE = config.site.url;
const DEFAULT_TASK_DIRS = config.tasks;

// ───────────────────────────── 枚举 ─────────────────────────────
export const IMPL_STATUS = {
  not_started: '未开始',
  in_progress: '开发中',
  implemented: '已实现（待验收）',
  accepted: '已验收',
  unknown: '未知',
};
// 实现目标（代码仓库 / 版本）在 spec.config.yaml 的 targets 中定义，个数不限
export const IMPLEMENTATION_TARGETS = TARGET_IDS;
export { targetName };

export function requirementStatuses(req, target) {
  // 原始登记（loadSpec）带 raw；resolveReq 的输出不带 raw，改读其 targets
  const targets = (req.raw ?? req).targets;
  if (target) return { implementation_status: targets?.[target]?.implementation_status ?? 'unknown' };
  return Object.fromEntries(IMPLEMENTATION_TARGETS.map((id) => [id, targets?.[id]?.implementation_status ?? 'unknown']));
}

function validateTargets(targets, at, errors) {
  if (targets === undefined) return;
  if (!targets || typeof targets !== 'object' || Array.isArray(targets)) {
    errors.push(`${at}: targets 应为按版本登记的映射`);
    return;
  }
  for (const [target, entry] of Object.entries(targets)) {
    const field = `${at}: targets.${target}`;
    if (!IMPLEMENTATION_TARGETS.includes(target)) errors.push(`${field} 不是 spec.config.yaml 中登记的实现目标（${IMPLEMENTATION_TARGETS.join(' / ')}）`);
    if (!entry || typeof entry !== 'object' || Array.isArray(entry)) {
      errors.push(`${field} 应为状态映射`);
      continue;
    }
    for (const [name, value] of Object.entries(entry)) {
      const allowed = name === 'implementation_status' ? IMPL_STATUS : {};
      if (typeof value !== 'string' || !Object.hasOwn(allowed, value)) errors.push(`${field}.${name}「${value}」无效`);
    }
  }
}

export const KINDS = { page: '页面', function: '页面内核心功能', rule: '文档级共用规则' };
const RELATIONS = { depends_on: '依赖', extends: '在其基础上扩展', related: '相关', conflicts: '存在冲突' };
export const PROTO_RELATIONS = { primary: '主原型', reference: '参考' };
export const DIMENSIONS = ['功能', '业务逻辑', '权限', '状态', '异常和极值', 'UI', '交互', '回归'];

const RE = {
  module: /^[A-Z]{2,6}$/,
  doc: /^[A-Z]{2,6}-[A-Z]{2,8}$/,
  req: /^[A-Z]{2,6}-[A-Z]{2,8}-\d{3}$/,
  ac: /^[A-Z]{2,6}-[A-Z]{2,8}-AC-\d{3}$/,
  q: /^Q-?\d+$/,
};

// ───────────────────────────── Git 与文件读取 ─────────────────────────────
function git(args) {
  return execFileSync('git', args, { cwd: ROOT, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 256 * 1024 * 1024 });
}
function tryGit(args) {
  try {
    return git(args);
  } catch {
    return null;
  }
}
const gitAvailable = () => tryGit(['rev-parse', '--is-inside-work-tree'])?.trim() === 'true';
const resolveCommit = (ref) => tryGit(['rev-parse', '--verify', '--quiet', `${ref}^{commit}`])?.trim() || null;

/** 读取某个版本的仓库内容；ref 为 null 时读当前工作区 */
export function repo(ref) {
  const cache = new Map();
  return {
    ref,
    label: ref ? ref.slice(0, 7) : '工作区',
    read(p) {
      if (cache.has(p)) return cache.get(p);
      let text = null;
      if (!ref) {
        const f = path.join(ROOT, p);
        text = existsSync(f) && statSync(f).isFile() ? readFileSync(f, 'utf8') : null;
      } else text = tryGit(['show', `${ref}:./${p}`]); // ./ 让路径相对需求库根目录，嵌入项目子目录时同样有效
      // 统一换行符：Windows 上 Git 可能把工作区文件转成 CRLF，而提交里是 LF，不统一会误报「内容已变化」
      if (text != null) text = text.replace(/\r\n/g, '\n');
      cache.set(p, text);
      return text;
    },
    list(dir) {
      if (ref) return (tryGit(['ls-tree', '-r', '--name-only', ref, '--', dir]) ?? '').split('\n').filter(Boolean);
      const out = [];
      const walk = (d) => {
        const full = path.join(ROOT, d);
        if (!existsSync(full)) return;
        for (const name of readdirSync(full)) {
          const rel = `${d}/${name}`;
          if (statSync(path.join(ROOT, rel)).isDirectory()) walk(rel);
          else out.push(rel);
        }
      };
      walk(dir);
      return out;
    },
  };
}

// ───────────────────────────── 文本工具 ─────────────────────────────
const decode = (s) =>
  s.replace(/&nbsp;/g, ' ').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;/g, "'").replace(/&amp;/g, '&');
const plain = (html) => decode(String(html).replace(/<[^>]+>/g, '')).replace(/\s+/g, ' ').trim();
// 去掉标题前的编号：「1. 」「功能点 1｜」
const normTitle = (s) => plain(s).replace(/^\d+[.．、]\s*/, '').replace(/^功能点\s*\d+\s*[｜|]\s*/, '').trim();
const hash = (s) => createHash('sha1').update(s ?? '\u0000missing').digest('hex').slice(0, 12);
const escRe = (s) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
/** 与 github-slugger 一致的标题锚点（Markdown / MDX 标题） */
export const slug = (s) => s.toLowerCase().replace(/[^\p{L}\p{M}\p{N}\p{Pc} -]/gu, '').replace(/ /g, '-');

function frontmatter(text) {
  const m = /^---\r?\n([\s\S]*?)\r?\n---\r?\n?/.exec(text ?? '');
  if (!m) return { data: {}, body: text ?? '' };
  let data = {};
  try {
    data = yaml.load(m[1]) ?? {};
  } catch {}
  return { data, body: text.slice(m[0].length) };
}

/** 按锚点（HTML id 或 Markdown 标题 slug）或标题文字截取章节，返回 { title, text }；不传定位则返回整个文件 */
export function section(text, { anchor, heading } = {}) {
  if (text == null) return null;
  if (!anchor && !heading) return { title: null, text };
  if (anchor) {
    const m = new RegExp(`<h([1-6])\\b[^>]*\\bid=["']${escRe(anchor)}["'][^>]*>([\\s\\S]*?)</h\\1>`).exec(text);
    if (m) {
      const rest = text.slice(m.index + m[0].length);
      const end = rest.search(new RegExp(`<h[1-${m[1]}]\\b`));
      return { title: normTitle(m[2]), anchor, text: m[0] + (end < 0 ? rest : rest.slice(0, end)) };
    }
  }
  const lines = text.split('\n');
  for (let i = 0; i < lines.length; i++) {
    const h = /^(#{1,6})\s+(.+?)\s*(?:\{#([\w-]+)\})?\s*$/.exec(lines[i]);
    if (!h) continue;
    const t = normTitle(h[2]);
    const hit = anchor ? h[3] === anchor || slug(plain(h[2])) === anchor : t === normTitle(heading);
    if (!hit) continue;
    let j = i + 1;
    while (j < lines.length && !(new RegExp(`^#{1,${h[1].length}}\\s`).test(lines[j]))) j++;
    return { title: t, anchor: h[3] ?? slug(plain(h[2])), text: lines.slice(i, j).join('\n') };
  }
  return null;
}

/** 从章节中提取表格行（HTML <tr><td> 或 Markdown 管道表），返回 [[单元格…]] */
function tableRows(text) {
  if (!text) return [];
  const rows = [];
  for (const m of text.matchAll(/<tr\b[^>]*>([\s\S]*?)<\/tr>/g)) {
    const cells = [...m[1].matchAll(/<td\b[^>]*>([\s\S]*?)<\/td>/g)].map((c) => plain(c[1]));
    if (cells.length) rows.push(cells);
  }
  if (rows.length) return rows;
  const md = text.split('\n').filter((l) => /^\s*\|/.test(l));
  return md
    .slice(1)
    .filter((l) => !/^\s*\|[\s:|-]+\|\s*$/.test(l))
    .map((l) => l.trim().replace(/^\||\|$/g, '').split(/(?<!\\)\|/).map((c) => plain(c)));
}

/** 待确认事项：HTML <ol> 的第 n 项记为 Qn；Markdown 表格第一列为 Qn；或 Markdown 有序列表 */
function openQuestions(text) {
  const out = new Map();
  if (!text) return out;
  const ol = /<ol\b[^>]*>([\s\S]*?)<\/ol>/.exec(text);
  if (ol) {
    [...ol[1].matchAll(/<li\b[^>]*>([\s\S]*?)<\/li>/g)].forEach((m, i) => out.set(`Q${i + 1}`, plain(m[1])));
    return out;
  }
  for (const r of tableRows(text)) if (RE.q.test(r[0])) out.set(r[0], r.slice(1).filter(Boolean).join('｜'));
  if (out.size) return out;
  for (const m of text.matchAll(/^\s*(\d+)\.\s+(.+)$/gm)) out.set(`Q${m[1]}`, plain(m[2]));
  return out;
}

/** 原型 HTML 引用的本地脚本与样式（用于版本比较与阅读清单） */
function protoAssets(src, file) {
  const html = src.read(file);
  if (!html) return [];
  const out = new Set();
  for (const m of html.matchAll(/<(?:script|link)\b[^>]*?\b(?:src|href)=["']([^"'#?]+\.(?:js|css))["']/g)) {
    if (/^(https?:)?\/\//.test(m[1])) continue;
    out.add(m[1].startsWith('/') ? `public${m[1]}` : path.posix.normalize(path.posix.join(path.posix.dirname(file), m[1])));
  }
  return [...out].sort();
}

// ───────────────────────────── 读取需求库 ─────────────────────────────
const versionNum = (v) => (v ? String(v).replace(/^v/i, '').split('.').map(Number) : []);
function latestEntry(entries) {
  return [...(entries ?? [])].sort((a, b) => {
    const d = new Date(b.date) - new Date(a.date);
    if (d) return d;
    const [x, y] = [versionNum(a.version), versionNum(b.version)];
    for (let i = 0; i < Math.max(x.length, y.length); i++) if ((y[i] ?? 0) !== (x[i] ?? 0)) return (y[i] ?? 0) - (x[i] ?? 0);
    return 0;
  })[0];
}
const ymd = (d) => (d instanceof Date ? d.toISOString().slice(0, 10) : d ? String(d) : '');
const loadYaml = (src, p, problems) => {
  const t = src.read(p);
  if (t == null) return null;
  try {
    return yaml.load(t) ?? {};
  } catch (e) {
    problems.push(`${p}: YAML 解析失败：${e.message.split('\n')[0]}`);
    return null;
  }
};

/**
 * 读取某个版本的需求库。返回 { modules, docs, reqs, acs, problems }。
 * problems 是加载阶段即可发现的错误（重复 ID、YAML 错误），lint 会一并输出。
 */
export function loadSpec(src) {
  const problems = [];
  const files = src.list('docs/modules');
  const modules = new Map();
  for (const f of files.filter((f) => /^docs\/modules\/[^/]+\/module\.yaml$/.test(f))) {
    const id = f.split('/')[2];
    const data = loadYaml(src, f, problems) ?? {};
    modules.set(id, { id, name: data.name ?? id, code: data.code, file: f });
  }
  const docs = new Map();
  const reqs = new Map();
  const acs = new Map();
  for (const f of files.filter((f) => /^docs\/modules\/[^/]+(\/[^/]+)?\/requirements\.yaml$/.test(f)).sort()) {
    const dir = path.posix.dirname(f);
    const key = dir.replace(/^docs\/modules\//, '');
    const moduleDir = key.split('/')[0];
    const data = loadYaml(src, f, problems);
    if (!data) continue;
    const metaFile = `${dir}/${key.includes('/') ? 'feature.yaml' : 'module.yaml'}`;
    const meta = loadYaml(src, metaFile, problems) ?? {};
    const changelog = loadYaml(src, `${dir}/changelog.yaml`, problems) ?? {};
    const latest = latestEntry(changelog.entries);
    const doc = {
      doc_id: data.doc_id,
      key,
      dir,
      file: f,
      module_id: data.module_id,
      module_dir: moduleDir,
      title: meta.title ?? meta.name ?? key,
      ownership: meta.ownership,
      url: `/modules/${key}`,
      spec_version: latest?.version ?? null,
      version_date: ymd(latest?.date),
      version_note: latest?.note ?? '',
      changelog: changelog.entries ?? [],
      defaults: data.defaults ?? {},
      context: data.context ?? [],
      acceptance_source: data.acceptance_source,
      open_questions_source: data.open_questions_source,
      raw: data,
      reqs: [],
      acs: [],
    };
    if (docs.has(doc.doc_id)) problems.push(`${f}: 文档 ID ${doc.doc_id} 与 ${docs.get(doc.doc_id).file} 重复`);
    docs.set(doc.doc_id, doc);
    for (const r of data.requirements ?? []) {
      const req = {
        ...r,
        doc,
        module_id: doc.module_id,
        related_requirements: r.related_requirements ?? [],
        prototypes: r.prototypes ?? [],
        rules: r.rules ?? [],
        open_questions: r.open_questions ?? [],
        raw: r,
      };
      const id = r.requirement_id;
      validateTargets(r.targets, `${f}: ${id}`, problems);
      if (reqs.has(id) || acs.has(id) || docs.has(id)) problems.push(`${f}: ID ${id} 重复（已出现在 ${(reqs.get(id) ?? acs.get(id))?.doc.file ?? '文档 ID'}）`);
      else reqs.set(id, req);
      doc.reqs.push(req);
    }
    for (const a of data.acceptance_cases ?? []) {
      const ac = { ...a, doc, covers: a.covers ?? [], open_questions: a.open_questions ?? [], raw: a };
      if (acs.has(a.id) || reqs.has(a.id)) problems.push(`${f}: ID ${a.id} 重复`);
      else acs.set(a.id, ac);
      doc.acs.push(ac);
    }
  }
  return { src, modules, docs, reqs, acs, problems };
}

// 章节、验收表、待确认事项的解析（针对某个版本的内容）
const docPath = (doc, file) => `${doc.dir}/${file}`;
const contextPath = (doc, context) => path.posix.normalize(docPath(doc, context.file));
export function reqSection(spec, req) {
  return section(spec.src.read(docPath(req.doc, req.source?.file ?? '')), req.source ?? {});
}
export function pageAnchor(spec, req) {
  const file = req.source?.file ?? '';
  if (req.source?.anchor) return req.source.anchor;
  if (req.source?.heading) return reqSection(spec, req)?.anchor ?? null;
  if (!/^02-pages\//.test(file)) return null;
  const fm = frontmatter(spec.src.read(docPath(req.doc, file))).data;
  return fm.anchor ?? `page-${path.posix.basename(file).replace(/\.mdx?$/, '').replace(/^\d+-/, '')}`;
}
function derivedTitle(spec, req) {
  const file = req.source?.file;
  if (!file) return null;
  if (!req.source.anchor && !req.source.heading) return frontmatter(spec.src.read(docPath(req.doc, file))).data.title ?? null;
  return reqSection(spec, req)?.title ?? null;
}
export function acceptanceRows(spec, doc) {
  const s = doc.acceptance_source;
  if (!s) return null;
  const sec = section(spec.src.read(docPath(doc, s.file)), s);
  if (!sec) return null;
  // 模板占位行（「待补充」或空行）不算验收场景
  return tableRows(sec.text).filter((c) => c[0] && c[0] !== '待补充').map((cells) => ({ scenario: cells[0], expected: cells[1] ?? '', cells }));
}
export function docOpenQuestions(spec, doc) {
  const candidates = doc.open_questions_source
    ? [doc.open_questions_source]
    : [
        { file: '03-limits.md', anchor: 'section-open-questions' },
        { file: '03-limits.mdx', heading: '待确认事项' },
        { file: '03-limits.md', heading: '待确认事项' },
      ];
  for (const c of candidates) {
    const sec = section(spec.src.read(docPath(doc, c.file)), c);
    if (sec) return openQuestions(sec.text);
  }
  return new Map();
}
export const protoFile = (url) => `public${String(url).split(/[?#]/)[0]}`;

// ───────────────────────────── 解析单条需求 ─────────────────────────────
export function resolveReq(spec, req, { withHistory = false, target } = {}) {
  const doc = req.doc;
  const rows = acceptanceRows(spec, doc) ?? [];
  const questions = docOpenQuestions(spec, doc);
  const acceptance = [...spec.acs.values()]
    .filter((a) => a.covers.includes(req.requirement_id) && !a.retired)
    .map((a) => {
      const row = rows.find((r) => r.scenario === a.scenario);
      return { id: a.id, dimension: a.dimension, scenario: a.scenario, expected: row?.expected ?? null, open_questions: a.open_questions, covers: a.covers };
    });
  const children = doc.reqs.filter((r) => r.parent === req.requirement_id).map((r) => r.requirement_id);
  const parent = req.parent ? spec.reqs.get(req.parent) : null;
  const reverse = [];
  for (const r of spec.reqs.values())
    for (const rel of r.related_requirements)
      if (rel.id === req.requirement_id) reverse.push({ id: r.requirement_id, title: r.title, relation: rel.relation, note: rel.note });
  const sharedProtos = req.prototypes.map((p) => {
    const file = protoFile(p.url);
    const others = [];
    for (const r of spec.reqs.values())
      for (const q of r.prototypes)
        if (r !== req && protoFile(q.url) === file) others.push({ id: r.requirement_id, url: q.url, relation: q.relation });
    return { ...p, file, exists: spec.src.read(file) != null, assets: protoAssets(spec.src, file), shared_with: others };
  });
  const uiux = frontmatter(spec.src.read('docs/standards/ui-ux.md')).data;
  const anchor = pageAnchor(spec, req);
  const out = {
    requirement_id: req.requirement_id,
    module_id: req.module_id,
    module: spec.modules.get(req.doc.module_dir),
    title: req.title,
    kind: req.kind,
    parent: req.parent ?? null,
    spec_version: doc.spec_version,
    ...requirementStatuses(req, target),
    targets: req.raw.targets ?? {},
    ...(target ? { target } : {}),
    related_requirements: req.related_requirements.map((r) => {
      const t = spec.reqs.get(r.id);
      return { ...r, title: t?.title ?? null, exists: !!t };
    }),
    prototypes: sharedProtos,
    acceptance_cases: acceptance.map((a) => a.id),
    updated_at: withHistory ? lastChanged(req) : null,
    // 以下为阅读清单所需的派生信息
    doc: { doc_id: doc.doc_id, title: doc.title, dir: doc.dir, url: doc.url, version_date: doc.version_date, version_note: doc.version_note, ownership: doc.ownership },
    prd: { file: docPath(doc, req.source?.file ?? ''), anchor, url: `${doc.url}${anchor ? `#${anchor}` : ''}` },
    parent_info: parent ? { id: parent.requirement_id, title: parent.title, file: docPath(doc, parent.source.file), prototypes: parent.prototypes } : null,
    children,
    context: doc.context.map((c) => {
      const file = contextPath(doc, c);
      const key = path.posix.dirname(file).replace(/^docs\/modules\//, '').replace(/\/02-pages$/, '');
      const anchor = c.anchor ?? section(spec.src.read(file), c)?.anchor;
      return { ...c, path: file, url: `/modules/${key}${anchor ? `#${anchor}` : ''}` };
    }),
    rules: req.rules.map((id) => ({ id, file: `docs/rules/${id}.md`, exists: spec.src.read(`docs/rules/${id}.md`) != null })),
    rule_requirements: req.related_requirements
      .filter((r) => spec.reqs.get(r.id)?.kind === 'rule')
      .map((r) => {
        const t = spec.reqs.get(r.id);
        const anchor = t.source.anchor ?? reqSection(spec, t)?.anchor;
        return { id: r.id, title: t.title, file: docPath(t.doc, t.source.file), anchor, url: `${t.doc.url}#${anchor ?? ''}` };
      }),
    uiux: { file: 'docs/standards/ui-ux.md', status: uiux.status ?? null, empty: !uiux.status || /待补充/.test(uiux.status) },
    acceptance,
    acceptance_source: doc.acceptance_source ? `${docPath(doc, doc.acceptance_source.file)}#${doc.acceptance_source.anchor ?? doc.acceptance_source.heading}` : null,
    open_questions: [...new Set([...req.open_questions, ...acceptance.flatMap((a) => a.open_questions)])].sort((a, b) => a.replace(/\D/g, '') - b.replace(/\D/g, '')).map((q) => ({ id: q, text: questions.get(q) ?? null })),
    note: req.note ?? null,
  };
  out.gate = gate(out);
  return out;
}

/** 前置检查：任何一项为 feedback 时，Agent 必须先向产品反馈，不得开始开发或自行补全规则 */
function gate(r) {
  const items = [];
  const add = (level, text) => items.push({ level, text });
  if (r.open_questions.length) add('feedback', `关联待确认事项 ${r.open_questions.map((q) => q.id).join('、')} 未关闭，涉及部分不得自行决定`);
  if (r.acceptance.length) add('ok', `验收用例 ${r.acceptance.length} 条`);
  else if (r.parent_info) add('feedback', `本需求没有直接关联的验收用例（父需求 ${r.parent_info.id} 的用例需人工判断是否覆盖）`);
  else add('feedback', '缺少验收标准（没有登记验收用例）');
  const missingRows = r.acceptance.filter((a) => a.expected == null);
  if (missingRows.length) add('feedback', `验收用例 ${missingRows.map((a) => a.id).join('、')} 在 PRD 中找不到对应行`);
  if (r.uiux.empty) add('feedback', `全局 UX/UI 规范（${r.uiux.file}）状态为「${r.uiux.status ?? '缺失'}」，界面细节不得自行编造，需确认以原型为准`);
  if (r.kind === 'page' && !r.prototypes.length) add('warn', '页面需求没有登记 HTML 原型');
  for (const p of r.prototypes) if (!p.exists) add('feedback', `原型文件不存在：${p.file}`);
  for (const rel of r.related_requirements) {
    if (!rel.exists) add('feedback', `关联需求 ${rel.id} 不存在`);
    if (rel.relation === 'conflicts') add('feedback', `与 ${rel.id} 存在已登记冲突：${rel.note ?? ''}`);
  }
  for (const rule of r.rules) if (!rule.exists) add('feedback', `公共规则不存在：${rule.file}`);
  if (r.doc.ownership && r.doc.ownership.status !== '已确认') add('warn', `文档模块归属待确认：${r.doc.ownership.note ?? ''}`);
  return { items, result: items.some((i) => i.level === 'feedback') ? 'feedback_required' : 'ready' };
}

// ───────────────────────────── 版本比较 ─────────────────────────────
/** 某版本下需求的「内容指纹」：分组件计算，便于说明是哪部分变了 */
function fingerprint(mapping, content, id, target) {
  const req = mapping.reqs.get(id);
  if (!req) return null;
  const comps = {};
  const sec = reqSection(content, req);
  comps[`正文 ${req.source?.file}${req.source?.anchor ? '#' + req.source.anchor : ''}`] = hash(sec?.text);
  const own = content === mapping ? req : content.reqs?.get(id);
  if (content.reqs) {
    // 实现状态（targets）是交付进度而不是需求内容：比较时去掉，回写状态不会让开发任务被误判为「需求已变化」
    const { targets: _status, ...meta } = own?.raw ?? {};
    comps['元数据 requirements.yaml'] = own ? hash(JSON.stringify(meta)) : 'absent';
  }
  for (const c of req.doc.context) comps[`上下文 ${c.file}#${c.anchor ?? c.heading}（${c.title}）`] = hash(section(content.src.read(contextPath(req.doc, c)), c)?.text);
  for (const p of req.prototypes) {
    const file = protoFile(p.url);
    comps[`原型 ${file}`] = hash(content.src.read(file));
    for (const a of protoAssets(content.src, file)) comps[`原型资源 ${a}`] = hash(content.src.read(a));
  }
  for (const rule of req.rules) comps[`公共规则 docs/rules/${rule}.md`] = hash(content.src.read(`docs/rules/${rule}.md`));
  for (const rel of req.related_requirements) {
    const t = mapping.reqs.get(rel.id);
    if (t && ['depends_on', 'extends'].includes(rel.relation)) comps[`依赖需求 ${rel.id}`] = hash(reqSection(content, t)?.text);
  }
  const rows = acceptanceRows(content, req.doc) ?? [];
  for (const a of mapping.acs.values())
    if (a.covers.includes(id)) comps[`验收用例 ${a.id}`] = hash(JSON.stringify(rows.find((r) => r.scenario === a.scenario)?.cells ?? null));
  return comps;
}

/** 比较需求在两个版本之间的变化；旧版本若尚无元数据登记，按新版本的登记去读旧内容 */
function compareReq(id, fromSpec, toSpec, target) {
  const mapping = toSpec.reqs.has(id) ? toSpec : fromSpec;
  const a = fingerprint(mapping, fromSpec, id, target);
  const b = fingerprint(mapping, toSpec, id, target);
  if (!a || !b) return { id, changed: true, changes: ['需求在其中一个版本不存在'] };
  const notes = [];
  if (!fromSpec.reqs.has(id)) notes.push(`旧版本 ${fromSpec.src.label} 尚无该需求的元数据登记，已按当前登记比较内容`);
  const changes = Object.keys({ ...a, ...b }).filter((k) => a[k] !== b[k] && !(k.startsWith('元数据') && !fromSpec.reqs.has(id)));
  return { id, changed: changes.length > 0, changes, notes };
}

/** 需求正文（来源章节）最后一次在 Git 中发生变化的日期与提交 */
function lastChanged(req) {
  if (!gitAvailable()) return null;
  const file = docPath(req.doc, req.source?.file ?? '');
  const log = (tryGit(['log', '--format=%H %cs', '--', file]) ?? '').split('\n').filter(Boolean).map((l) => l.split(' '));
  if (!log.length) return { date: null, commit: null, note: '尚未提交' };
  const textAt = (ref) => section(ref ? tryGit(['show', `${ref}:./${file}`]) : repo(null).read(file), req.source)?.text ?? null;
  const dirty = textAt(null) !== textAt(log[0][0]);
  let i = 0;
  const head = textAt(log[0][0]);
  while (i + 1 < log.length && textAt(log[i + 1][0]) === head) i++;
  return { date: log[i][1], commit: log[i][0].slice(0, 7), dirty };
}

// ───────────────────────────── lint ─────────────────────────────
export function lint({ base } = {}) {
  const src = repo(null);
  const spec = loadSpec(src);
  const errors = [...spec.problems];
  const warns = [];
  const codes = new Map();
  for (const m of spec.modules.values()) {
    if (!m.code) errors.push(`${m.file}: 缺少 code（需求 ID 模块代码）`);
    else if (!RE.module.test(m.code)) errors.push(`${m.file}: code「${m.code}」应为 2–6 位大写字母`);
    else if (codes.has(m.code)) errors.push(`${m.file}: code ${m.code} 与 ${codes.get(m.code)} 重复`);
    else codes.set(m.code, m.file);
  }
  // 每个文档目录都要有 requirements.yaml
  const files = src.list('docs/modules');
  const docDirs = new Set(files.filter((f) => /\/(feature\.yaml|0[1-4]-[^/]+\.mdx?|02-pages\/[^/]+\.mdx?)$/.test(f)).map((f) => f.replace(/\/(02-pages\/)?[^/]+$/, '')));
  for (const d of docDirs) if (!files.includes(`${d}/requirements.yaml`)) errors.push(`${d}: 缺少 requirements.yaml（每份需求文档都要登记需求 ID）`);

  for (const doc of spec.docs.values()) {
    const f = doc.file;
    if (!RE.doc.test(doc.doc_id ?? '')) errors.push(`${f}: doc_id「${doc.doc_id}」格式应为 <模块代码>-<文档代码>，如 PROJ-WF`);
    if (doc.module_id !== doc.module_dir) errors.push(`${f}: module_id「${doc.module_id}」与所在模块目录「${doc.module_dir}」不一致`);
    const code = spec.modules.get(doc.module_dir)?.code;
    if (code && doc.doc_id && !doc.doc_id.startsWith(`${code}-`)) warns.push(`${f}: doc_id ${doc.doc_id} 的前缀与当前模块代码 ${code} 不同（文档迁移模块后保留原 ID 属正常）`);
    for (const [k, v] of Object.entries(doc.defaults)) {
      if (k === 'spec_status' || k === 'implementation_status') errors.push(`${f}: defaults.${k} 不支持；实现状态必须按 targets.<实现目标> 登记`);
    }
    for (const c of doc.context) if (!section(src.read(contextPath(doc, c)), c)) errors.push(`${f}: context ${c.file}#${c.anchor ?? c.heading} 找不到`);
    const legacyPrefixes = doc.raw.legacy_requirement_prefixes ?? [];
    if (!Array.isArray(legacyPrefixes) || legacyPrefixes.some((prefix) => typeof prefix !== 'string' || !RE.doc.test(prefix))) {
      errors.push(`${f}: legacy_requirement_prefixes 应为文档 ID 列表`);
    }
    const requirementPrefixes = new Set([doc.doc_id, ...(Array.isArray(legacyPrefixes) ? legacyPrefixes : [])]);
    const questions = docOpenQuestions(spec, doc);
    const covered = new Map();
    for (const req of doc.reqs) {
      const id = req.requirement_id;
      const at = `${f}: ${id}`;
      if (!RE.req.test(id ?? '') || !requirementPrefixes.has(id.slice(0, -4))) {
        errors.push(`${at}: ID 格式应为 ${doc.doc_id}-NNN，迁移需求可沿用已登记的原前缀`);
      }
      if (!KINDS[req.kind]) errors.push(`${at}: kind「${req.kind}」应为 ${Object.keys(KINDS).join('/')}`);
      if (Object.hasOwn(req.raw, 'spec_status') || Object.hasOwn(req.raw, 'implementation_status')) errors.push(`${at}: 实现状态必须登记在 targets.<实现目标> 下（${IMPLEMENTATION_TARGETS.join(' / ')}），不支持共享状态`);
      if (!req.title) errors.push(`${at}: 缺少 title`);
      const file = req.source?.file;
      const text = file ? src.read(docPath(doc, file)) : null;
      if (!file || text == null) {
        errors.push(`${at}: source.file「${file}」不存在`);
      } else {
        const sec = section(text, req.source);
        if (!sec) errors.push(`${at}: 在 ${file} 中找不到锚点 / 标题「${req.source.anchor ?? req.source.heading}」`);
        const t = derivedTitle(spec, req);
        if (t && req.title && normTitle(t) !== normTitle(req.title)) errors.push(`${at}: title「${req.title}」与 PRD 标题「${t}」不一致（PRD 改名后同步修改 title，ID 不变）`);
        if (req.kind === 'page') {
          if (!/^02-pages\//.test(file) || req.source.anchor || req.source.heading) errors.push(`${at}: kind=page 的 source 应为整份 02-pages 文件（不写 anchor）`);
          if (covered.has(file)) errors.push(`${at}: ${file} 已由 ${covered.get(file)} 登记，一个页面只对应一条 page 需求`);
          covered.set(file, id);
        }
      }
      if (req.kind === 'function') {
        const p = spec.reqs.get(req.parent);
        if (!p) errors.push(`${at}: parent「${req.parent}」不存在`);
        else if (p.doc !== doc) errors.push(`${at}: parent 应在同一文档内`);
      } else if (req.parent) errors.push(`${at}: 只有 kind=function 可以填写 parent`);
      for (const rel of req.related_requirements) {
        if (!spec.reqs.has(rel.id)) errors.push(`${at}: related_requirements 中的 ${rel.id} 不存在`);
        if (rel.id === id) errors.push(`${at}: 不能关联自身`);
        if (!RELATIONS[rel.relation]) errors.push(`${at}: relation「${rel.relation}」应为 ${Object.keys(RELATIONS).join('/')}`);
      }
      for (const p of req.prototypes) {
        if (!p.url?.startsWith('/')) errors.push(`${at}: 原型 url「${p.url}」应以 / 开头（public/ 下的站内地址）`);
        else if (src.read(protoFile(p.url)) == null) errors.push(`${at}: 原型文件 ${protoFile(p.url)} 不存在`);
        if (!PROTO_RELATIONS[p.relation]) errors.push(`${at}: 原型 relation「${p.relation}」应为 primary/reference`);
        if (!p.scope) errors.push(`${at}: 原型 ${p.url} 缺少 scope（说明本需求使用原型的哪一部分）`);
      }
      for (const r of req.rules) if (src.read(`docs/rules/${r}.md`) == null) errors.push(`${at}: 公共规则 docs/rules/${r}.md 不存在`);
      for (const q of req.open_questions) if (!questions.has(q)) errors.push(`${at}: 待确认事项 ${q} 在 03 中不存在`);
    }
    // 每个页面文件都要登记
    for (const pf of files.filter((x) => x.startsWith(`${doc.dir}/02-pages/`) && /\.mdx?$/.test(x)))
      if (!covered.has(pf.slice(doc.dir.length + 1))) errors.push(`${f}: 页面 ${pf} 没有对应的 page 需求 ID`);
    // 正文里嵌入的原型都要在元数据中明确关联
    const registered = new Set(doc.reqs.flatMap((r) => r.prototypes.map((p) => protoFile(p.url))));
    for (const sf of files.filter((x) => x.startsWith(`${doc.dir}/`) && /^(?:02-pages\/)?[^/]+\.mdx?$/.test(x.slice(doc.dir.length + 1)))) {
      const body = (src.read(sf) ?? '').replace(/\{\/\*[\s\S]*?\*\/\}/g, '').replace(/<!--[\s\S]*?-->/g, '');
      for (const m of body.matchAll(/<(?:Prototype|iframe)\b[^>]*?\bsrc=["']([^"']+)["']/g))
        if (!registered.has(protoFile(decode(m[1])))) errors.push(`${sf}: 嵌入的原型 ${m[1]} 没有在 requirements.yaml 中关联到任何需求`);
    }
    // 验收用例
    const rows = acceptanceRows(spec, doc);
    if (doc.acs.length && !rows) errors.push(`${f}: 有验收用例但 acceptance_source 找不到验收表`);
    const used = new Map();
    for (const ac of doc.acs) {
      const at = `${f}: ${ac.id}`;
      if (!RE.ac.test(ac.id ?? '') || !requirementPrefixes.has(ac.id.slice(0, -7))) errors.push(`${at}: 验收用例 ID 格式应为 ${doc.doc_id}-AC-NNN，迁移用例可沿用已登记的原前缀`);
      if (!ac.covers.length) errors.push(`${at}: covers 不能为空`);
      for (const c of ac.covers) if (!spec.reqs.has(c)) errors.push(`${at}: covers 中的 ${c} 不存在`);
      if (!DIMENSIONS.includes(ac.dimension)) errors.push(`${at}: dimension「${ac.dimension}」应为 ${DIMENSIONS.join('/')}`);
      for (const q of ac.open_questions) if (!questions.has(q)) errors.push(`${at}: 待确认事项 ${q} 不存在`);
      if (ac.retired) continue;
      const hits = (rows ?? []).filter((r) => r.scenario === ac.scenario);
      if (hits.length !== 1) errors.push(`${at}: 场景「${ac.scenario}」在验收表中匹配到 ${hits.length} 行（应为 1 行；PRD 改了场景名时同步修改 scenario，ID 不变）`);
      if (used.has(ac.scenario)) errors.push(`${at}: 场景与 ${used.get(ac.scenario)} 重复`);
      used.set(ac.scenario, ac.id);
    }
    for (const r of rows ?? []) if (!used.has(r.scenario)) errors.push(`${f}: 验收表中的场景「${r.scenario}」没有验收用例 ID`);
    for (const e of doc.changelog) for (const id of e.requirements ?? []) if (!spec.reqs.has(id) && !spec.acs.has(id)) errors.push(`${doc.dir}/changelog.yaml: ${e.version ?? ymd(e.date)} 引用的 ${id} 不存在`);
  }
  // 已提交的 ID 不得删除（防止复用）：默认与 HEAD 比较；CI 中用 --base <目标分支> 与合并目标比较
  const baseCommit = gitAvailable() ? resolveCommit(base || 'HEAD') : null;
  if (base && !baseCommit) errors.push(`--base ${base} 找不到对应提交（CI 中需要 fetch-depth: 0 或先 fetch 目标分支）`);
  if (baseCommit) {
    const head = loadSpec(repo(baseCommit));
    // 模板自带的示例文档（requirements.yaml 中 template_example: true）可以整体删除，不受此限制
    const exempt = new Set();
    for (const d of head.docs.values())
      if (d.raw.template_example === true) for (const id of [d.doc_id, ...d.reqs.map((r) => r.requirement_id), ...d.acs.map((a) => a.id)]) exempt.add(id);
    for (const id of [...head.reqs.keys(), ...head.acs.keys(), ...head.docs.keys()])
      if (!exempt.has(id) && !spec.reqs.has(id) && !spec.acs.has(id) && !spec.docs.has(id)) errors.push(`ID ${id} 已在 ${base || 'HEAD'} 中登记，不得删除或改号；不再使用时保留该 ID，并在 note 中说明停用去向（验收用例用 retired: true）`);
  }
  for (const w of warns) console.warn(`! ${w}`);
  const n = { docs: spec.docs.size, reqs: spec.reqs.size, acs: spec.acs.size };
  if (errors.length) {
    console.error(`\n需求元数据校验失败 ${errors.length} 处：\n  ${errors.join('\n  ')}`);
    process.exit(1);
  }
  console.log(`需求元数据校验通过：${n.docs} 份文档、${n.reqs} 条需求、${n.acs} 条验收用例，ID 唯一且引用全部有效。`);
}

// ───────────────────────────── 输出 ─────────────────────────────
const label = (map, k) => (map[k] ? `${map[k]}（${k}）` : k);
const mark = { ok: '✓', warn: '!', feedback: '✗' };

function printReq(r, spec) {
  const L = [];
  const p = (s = '') => L.push(s);
  const commit = gitAvailable() ? (spec.src.ref ? resolveCommit(spec.src.ref) : resolveCommit('HEAD')) : null;
  const dirty = !spec.src.ref && gitAvailable() ? (tryGit(['status', '--porcelain', '--', 'docs', 'public']) ?? '').trim() !== '' : false;
  p(`# ${r.requirement_id} ${r.title}`);
  if (r.target) p(`\n实现目标：${r.target}`);
  p();
  p(`前置检查：${r.gate.result === 'ready' ? '✓ 可以开始（仍需按清单逐项阅读）' : '✗ 需先向产品反馈，不得开始开发或自行补全规则'}`);
  for (const i of r.gate.items) p(`  ${mark[i.level]} ${i.text}`);
  p();
  p('## 元数据');
  p();
  p('| 字段 | 值 | 来源 |');
  p('| --- | --- | --- |');
  p(`| requirement_id | ${r.requirement_id} | requirements.yaml |`);
  p(`| module_id | ${r.module_id}（${r.module?.name ?? ''}，代码 ${r.module?.code ?? '—'}） | 目录 / module.yaml |`);
  p(`| 所属文档 | ${r.doc.doc_id} ${r.doc.title} | ${r.doc.dir} |`);
  p(`| title | ${r.title} | requirements.yaml，与 PRD 标题一致 |`);
  p(`| kind | ${label(KINDS, r.kind)}${r.parent ? `，父需求 ${r.parent}` : ''} | requirements.yaml |`);
  p(`| spec_version | ${r.spec_version ?? '未编号'}（${r.doc.version_date}） | changelog.yaml 最新一条 |`);
  for (const id of IMPLEMENTATION_TARGETS) p(`| ${id} implementation_status | ${label(IMPL_STATUS, requirementStatuses(r, id).implementation_status)} | requirements.yaml（人工维护，工具不修改） |`);
  p(`| related_requirements | ${r.related_requirements.map((x) => `${x.id}（${RELATIONS[x.relation] ?? x.relation}）`).join('、') || '—'} | requirements.yaml |`);
  p(`| prototypes | ${r.prototypes.map((x) => x.url).join('、') || '—'} | requirements.yaml |`);
  p(`| acceptance_cases | ${r.acceptance_cases.length ? `${r.acceptance_cases.length} 条：${r.acceptance_cases.join('、')}` : '—'} | 由验收用例 covers 反查 |`);
  p(`| updated_at | ${r.updated_at ? `${r.updated_at.date ?? '—'}（${r.updated_at.commit ?? '—'}）${r.updated_at.dirty ? '，工作区有未提交修改' : ''}` : '—'} | Git：来源章节最后一次变更 |`);
  p(`| Spec Git Commit | ${commit ?? '—'}${dirty ? '（docs/ 或 public/ 有未提交修改，不能作为开发基线）' : ''} | ${spec.src.ref ? `--at ${spec.src.ref}` : 'HEAD'} |`);
  p();
  p('## 阅读清单（按 docs/standards/agent-guide.md 的顺序）');
  p();
  p(`1. PRD：\`${r.prd.file}\`${r.prd.anchor ? `（锚点 #${r.prd.anchor}）` : ''}  站点：${SITE}${r.prd.url}`); // SITE 为空时输出站内路径
  if (r.parent_info) p(`   父需求：${r.parent_info.id} ${r.parent_info.title}（\`${r.parent_info.file}\`）`);
  if (r.children.length) p(`   子功能：${r.children.join('、')}`);
  if (r.note) p(`   说明：${r.note}`);
  p('2. 模块业务需求（本文档的上下文章节）：');
  for (const c of r.context) p(`   - ${c.title}：\`${c.path}\`#${c.anchor ?? c.heading}`);
  if (!r.context.length) p('   - 未登记');
  p('3. 公共业务规则：');
  for (const x of r.rules) p(`   - \`${x.file}\`${x.exists ? '' : '（不存在 ✗）'}`);
  for (const x of r.rule_requirements) p(`   - ${x.id} ${x.title}：\`${x.file}\`#${x.anchor}`);
  if (!r.rules.length && !r.rule_requirements.length) p('   - 无登记');
  const inherited = r.related_requirements.filter((x) => ['depends_on', 'extends'].includes(x.relation) && !r.rule_requirements.some((y) => y.id === x.id));
  for (const x of inherited) p(`   - 沿用：${x.id} ${x.title ?? ''}（${RELATIONS[x.relation]}${x.note ? `：${x.note}` : ''}）`);
  p(`4. 全局 UX/UI 规范：\`${r.uiux.file}\`（状态：${r.uiux.status ?? '缺失'}${r.uiux.empty ? ' ✗' : ''}）`);
  p('5. HTML 原型：');
  for (const x of r.prototypes) {
    p(`   - [${PROTO_RELATIONS[x.relation] ?? x.relation}] ${x.url} → \`${x.file}\`${x.exists ? '' : ' ✗ 不存在'}  ${SITE}${x.url}`);
    p(`     范围：${x.scope}`);
    if (x.assets.length) p(`     依赖资源：${x.assets.map((a) => `\`${a}\``).join('、')}`);
    if (x.shared_with.length) p(`     同一文件还关联：${x.shared_with.map((s) => `${s.id}（${s.url}，${PROTO_RELATIONS[s.relation]}）`).join('、')}`);
  }
  if (!r.prototypes.length) p(`   - 未登记${r.parent_info?.prototypes?.length ? `；父需求原型：${r.parent_info.prototypes.map((x) => x.url).join('、')}` : ''}`);
  p(`6. 验收标准（${r.acceptance.length} 条${r.acceptance_source ? `，正文取自 \`${r.acceptance_source}\`` : ''}）：`);
  if (r.acceptance.length) {
    p();
    p('| 验收用例 ID | 维度 | 场景 | 预期结果 | 待确认 |');
    p('| --- | --- | --- | --- | --- |');
    for (const a of r.acceptance) p(`| ${a.id} | ${a.dimension} | ${a.scenario} | ${a.expected ?? '✗ PRD 中找不到'} | ${a.open_questions.join('、') || ''} |`);
    p();
  }
  p(`7. 版本记录：${r.doc.doc_id} ${r.spec_version ?? '未编号'}（${r.doc.version_date}）。最新变更：${r.doc.version_note}`);
  p('8. 关联需求与影响范围：');
  for (const x of r.related_requirements) p(`   - → ${x.id} ${x.title ?? '✗ 不存在'}［${RELATIONS[x.relation] ?? x.relation}］${x.note ? `：${x.note}` : ''}`);
  for (const x of r.reverse ?? []) p(`   - ← ${x.id} ${x.title}［${RELATIONS[x.relation] ?? x.relation} 本需求］${x.note ? `：${x.note}` : ''}`);
  const shared = [...new Set(r.prototypes.flatMap((x) => x.shared_with.map((s) => s.id)))];
  if (shared.length) p(`   - 共用原型：${shared.join('、')}（修改原型相关实现时需回归）`);
  if (r.open_questions.length) {
    p('   - 待确认事项：');
    for (const q of r.open_questions) p(`     - ${q.id}：${q.text ?? '✗ 找不到'}`);
  }
  console.log(L.join('\n'));
}

function findTarget(spec, target) {
  if (spec.reqs.has(target)) return { type: 'req', item: spec.reqs.get(target) };
  if (spec.acs.has(target)) return { type: 'ac', item: spec.acs.get(target) };
  if (spec.docs.has(target)) return { type: 'doc', item: spec.docs.get(target) };
  if (target.startsWith('/') || target.startsWith('public/')) return { type: 'proto', file: target.startsWith('public/') ? target.split(/[?#]/)[0] : protoFile(target) };
  return null;
}

export function show(target, { at, json, implementationTarget }) {
  if (!target) fail('用法：pnpm spec show <需求ID|验收用例ID|文档ID|原型路径> [--target <版本>] [--at <commit>] [--json]');
  let src = repo(null);
  if (at) {
    const c = resolveCommit(at);
    if (!c) fail(`找不到提交：${at}`);
    src = repo(c);
  }
  let spec = loadSpec(src);
  let note = null;
  if (at && !findTarget(spec, target)) {
    // 旧提交尚无元数据登记：用当前登记定位旧内容
    const cur = loadSpec(repo(null));
    if (findTarget(cur, target)) {
      note = `提交 ${at} 中尚无需求元数据登记，已按当前登记定位该提交中的内容。`;
      spec = { ...cur, src, reqs: cur.reqs, acs: cur.acs, docs: cur.docs };
    }
  }
  const t = findTarget(spec, target);
  if (!t) {
    const ids = [...spec.reqs.keys()].filter((k) => k.startsWith(target.split('-').slice(0, 2).join('-')));
    console.error(`✗ 需求不存在：${target}。不得猜测或自行编造需求，请向产品反馈。${ids.length ? `\n  同一文档已登记：${ids.join('、')}` : ''}`);
    process.exit(2);
  }
  if (note) (json ? console.error : console.log)(`> ${note}\n`);
  if (t.type === 'req') {
    const r = resolveReq(spec, t.item, { withHistory: !at, target: implementationTarget });
    r.reverse = [];
    for (const x of spec.reqs.values()) for (const rel of x.related_requirements) if (rel.id === r.requirement_id) r.reverse.push({ id: x.requirement_id, title: x.title, relation: rel.relation, note: rel.note });
    if (json) return console.log(JSON.stringify(r, (k, v) => (k === 'raw' || k === 'doc' && v?.reqs ? undefined : v), 2));
    return printReq(r, spec);
  }
  if (t.type === 'ac') {
    const a = t.item;
    const row = (acceptanceRows(spec, a.doc) ?? []).find((r) => r.scenario === a.scenario);
    const out = { id: a.id, doc_id: a.doc.doc_id, dimension: a.dimension, scenario: a.scenario, expected: row?.expected ?? null, covers: a.covers, open_questions: a.open_questions, retired: !!a.retired, source: `${a.doc.dir}/${a.doc.acceptance_source?.file}#${a.doc.acceptance_source?.anchor ?? ''}` };
    if (json) return console.log(JSON.stringify(out, null, 2));
    console.log(`# ${a.id}\n\n- 维度：${a.dimension}\n- 场景：${a.scenario}\n- 预期结果：${out.expected ?? '✗ PRD 中找不到'}\n- 覆盖需求：${a.covers.join('、')}\n- 待确认：${a.open_questions.join('、') || '无'}\n- 来源：\`${out.source}\``);
    return;
  }
  if (t.type === 'doc') {
    const d = t.item;
    const rows = d.reqs.map((r) => ({ id: r.requirement_id, kind: r.kind, title: r.title, ...requirementStatuses(r, implementationTarget), parent: r.parent ?? null }));
    if (json) return console.log(JSON.stringify({ doc_id: d.doc_id, title: d.title, dir: d.dir, spec_version: d.spec_version, ...(implementationTarget ? { target: implementationTarget } : {}), requirements: rows, acceptance_cases: d.acs.map((a) => a.id) }, null, 2));
    console.log(`# ${d.doc_id} ${d.title}\n\n目录：\`${d.dir}\`　版本：${d.spec_version ?? '未编号'}（${d.version_date}）　验收用例：${d.acs.length} 条\n`);
    if (implementationTarget) console.log(`实现目标：${implementationTarget}\n`);
    const ids = implementationTarget ? [implementationTarget] : IMPLEMENTATION_TARGETS;
    console.log(`| ID | 类型 | 标题 | ${ids.map((id) => `${id} 实现状态`).join(' | ')} |\n| --- | --- | --- | ${ids.map(() => '---').join(' | ')} |`);
    for (const r of rows) {
      const statuses = implementationTarget ? IMPL_STATUS[r.implementation_status] : IMPLEMENTATION_TARGETS.map((id) => IMPL_STATUS[r[id]]).join(' | ');
      console.log(`| ${r.id} | ${KINDS[r.kind]}${r.parent ? ` ⊂ ${r.parent}` : ''} | ${r.title} | ${statuses} |`);
    }
    return;
  }
  // 原型反查
  const users = [];
  for (const r of spec.reqs.values()) for (const p of r.prototypes) if (protoFile(p.url) === t.file) users.push({ id: r.requirement_id, title: r.title, url: p.url, relation: p.relation, scope: p.scope });
  if (json) return console.log(JSON.stringify({ file: t.file, exists: src.read(t.file) != null, requirements: users }, null, 2));
  console.log(`# 原型 ${t.file}${src.read(t.file) == null ? '（文件不存在）' : ''}\n`);
  if (!users.length) console.log('没有需求关联此原型。');
  for (const u of users) console.log(`- ${u.id} ${u.title}：${u.url}［${PROTO_RELATIONS[u.relation]}］${u.scope}`);
}

export function list(filter, target) {
  const spec = loadSpec(repo(null));
  if (target) console.log(`实现目标：${target}\n`);
  console.log('| 模块 | 代码 |\n| --- | --- |');
  for (const m of [...spec.modules.values()].sort((a, b) => a.id.localeCompare(b.id))) console.log(`| ${m.id} ${m.name} | ${m.code ?? '—'} |`);
  console.log();
  const docs = [...spec.docs.values()].filter((d) => !filter || d.doc_id === filter || d.module_dir === filter);
  for (const d of docs) {
    console.log(`## ${d.doc_id} ${d.title}（${d.dir}，${d.spec_version ?? '未编号'}）\n`);
    const ids = target ? [target] : IMPLEMENTATION_TARGETS;
    console.log(`| ID | 类型 | 标题 | ${ids.map((id) => `${id} 实现状态`).join(' | ')} | 原型 | 验收用例 |\n| --- | --- | --- | ${ids.map(() => '---').join(' | ')} | --- | --- |`);
    for (const r of d.reqs) {
      const n = [...spec.acs.values()].filter((a) => a.covers.includes(r.requirement_id) && !a.retired).length;
      const statuses = requirementStatuses(r, target);
      const cells = target ? IMPL_STATUS[statuses.implementation_status] : IMPLEMENTATION_TARGETS.map((id) => IMPL_STATUS[statuses[id]]).join(' | ');
      console.log(`| ${r.requirement_id} | ${KINDS[r.kind]}${r.parent ? ` ⊂ ${r.parent}` : ''} | ${r.title} | ${cells} | ${r.prototypes.length} | ${n} |`);
    }
    console.log();
  }
  if (!docs.length) console.log('没有匹配的文档。');
}

export function diff(from, to) {
  if (!from) fail('用法：pnpm spec diff <from> [<to>]');
  const fc = resolveCommit(from);
  if (!fc) fail(`找不到提交：${from}`);
  const tc = to ? resolveCommit(to) : null;
  if (to && !tc) fail(`找不到提交：${to}`);
  const fromSpec = loadSpec(repo(fc));
  const toSpec = loadSpec(repo(tc));
  const ids = [...new Set([...toSpec.reqs.keys(), ...fromSpec.reqs.keys()])];
  const changed = ids.map((id) => compareReq(id, fromSpec, toSpec)).filter((c) => c.changed);
  console.log(`# 需求变化：${fc.slice(0, 7)} → ${tc ? tc.slice(0, 7) : '工作区'}\n`);
  if (!changed.length) return console.log('没有需求内容发生变化。');
  for (const c of changed) {
    const r = toSpec.reqs.get(c.id) ?? fromSpec.reqs.get(c.id);
    console.log(`- ${c.id} ${r?.title ?? ''}\n    ${c.changes.join('\n    ')}`);
  }
}

export function impact(dirs) {
  const taskDirs = dirs.length ? dirs : DEFAULT_TASK_DIRS;
  const toSpec = loadSpec(repo(null));
  const head = resolveCommit('HEAD');
  const tasks = [];
  for (const d of taskDirs) {
    const full = path.resolve(ROOT, d);
    if (!existsSync(full)) {
      console.log(`（${d} 不存在，跳过）`);
      continue;
    }
    for (const name of readdirSync(full).filter((n) => n.endsWith('.md') && n !== 'README.md')) {
      const { data } = frontmatter(readFileSync(path.join(full, name), 'utf8'));
      if (data.task_id && !data.report_id) tasks.push({ ...data, file: path.relative(ROOT, path.join(full, name)) });
    }
  }
  console.log(`# 开发任务影响检查（对比基准：${head ? head.slice(0, 7) : '—'} + 工作区）\n`);
  if (!tasks.length) return console.log('没有找到开发任务（Markdown frontmatter 需含 task_id）。');
  let affected = 0;
  for (const t of tasks) {
    const c = t.spec_commit ? resolveCommit(String(t.spec_commit)) : null;
    const head1 = `- ${t.task_id}（${t.file}，spec_commit ${t.spec_commit ?? '未填写'}${t.target ? `，实现目标 ${t.target}` : ''}）`;
    if (t.target != null && !IMPLEMENTATION_TARGETS.includes(t.target)) {
      affected++;
      console.log(`${head1}\n    ✗ target 无效，应为 ${IMPLEMENTATION_TARGETS.join(' 或 ')}`);
      continue;
    }
    if (!c) {
      affected++;
      console.log(`${head1}\n    ✗ spec_commit 无效或未填写，无法确认开发基线`);
      continue;
    }
    const fromSpec = loadSpec(repo(c));
    const results = (t.requirements ?? []).map((id) => (toSpec.reqs.has(id) || fromSpec.reqs.has(id) ? compareReq(id, fromSpec, toSpec, t.target) : { id, changed: true, changes: ['需求 ID 不存在'] }));
    const hit = results.filter((r) => r.changed);
    if (hit.length) affected++;
    console.log(`${head1}：${hit.length ? `✗ 受影响（${hit.map((h) => h.id).join('、')}）` : '✓ 需求未变化'}`);
    for (const r of results) {
      for (const n of r.notes ?? []) console.log(`    · ${r.id}：${n}`);
      for (const ch of r.changes) console.log(`    ✗ ${r.id} 变化：${ch}`);
    }
  }
  console.log(`\n共 ${tasks.length} 个任务，${affected} 个受影响。受影响的任务需重新读取需求（pnpm spec show <ID>），并由产品 / 负责人决定是否更新 spec_commit 后继续。`);
}

function fail(msg) {
  console.error(`✗ ${msg}`);
  process.exit(1);
}
