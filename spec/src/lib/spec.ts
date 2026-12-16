// 从 docs/ 读取并组装「模块 → 功能专题 → 四部分文档」。页面与组件只通过这里取数据。
import { getCollection, type CollectionEntry } from 'astro:content';
import { config } from './site';

export type ModuleEntry = CollectionEntry<'modules'>;
export type FeatureEntry = CollectionEntry<'features'>;
export type PageEntry = CollectionEntry<'pages'>;
export type ChangelogItem = CollectionEntry<'changelogs'>['data']['entries'][number];

export interface Doc {
  key: string; // 'project' 或 'project/workflow'
  kind: 'module' | 'feature';
  module: ModuleEntry;
  feature?: FeatureEntry;
  title: string;
  url: string;
  head: ModuleEntry['data'] | FeatureEntry['data'];
  overview?: CollectionEntry<'sections'>;
  pages: (PageEntry & { anchor: string; number: number })[];
  limits?: CollectionEntry<'sections'>;
  source?: CollectionEntry<'sections'>;
  changelog: ChangelogItem[]; // 新 → 旧
  version?: string;
  updated?: Date;
  hasContent: boolean;
}

/** 去掉注释与代码块后的正文，用于扫描原型、规则引用和锚点（避免把模板注释里的示例当真） */
export const liveBody = (body?: string) =>
  (body ?? '').replace(/\{\/\*[\s\S]*?\*\/\}/g, '').replace(/<!--[\s\S]*?-->/g, '').replace(/^(```|~~~)[\s\S]*?^\1/gm, '');

const versionNum = (v?: string) => (v ? v.replace(/^v/i, '').split('.').map(Number) : []);
export function compareEntries(a: ChangelogItem, b: ChangelogItem) {
  const d = b.date.getTime() - a.date.getTime();
  if (d) return d;
  const [x, y] = [versionNum(a.version), versionNum(b.version)];
  for (let i = 0; i < Math.max(x.length, y.length); i++) if ((y[i] ?? 0) !== (x[i] ?? 0)) return (y[i] ?? 0) - (x[i] ?? 0);
  return 0;
}

export const fmtDate = (d?: Date) =>
  d ? new Intl.DateTimeFormat('sv-SE', { timeZone: config.site.timezone }).format(d) : '';

export const moduleUrl = (id: string) => `/modules/${id}`;
export const featureUrl = (key: string) => `/modules/${key}`;

let cache: Promise<Awaited<ReturnType<typeof loadAll>>> | undefined;
async function loadAll() {
  const [modules, features, sections, pages, changelogs] = await Promise.all([
    getCollection('modules'),
    getCollection('features'),
    getCollection('sections'),
    getCollection('pages'),
    getCollection('changelogs'),
  ]);
  modules.sort((a, b) => a.data.order - b.data.order);
  features.sort((a, b) => a.data.order - b.data.order || a.id.localeCompare(b.id));
  const featureIds = new Set(features.map((f) => f.id));
  const moduleIds = new Set(modules.map((m) => m.id));

  // 文件只能挂在已存在的模块 / 专题下，放错位置直接构建失败，避免内容悄悄丢失
  const owner = (id: string) => {
    const parts = id.split('/');
    const cut = parts.indexOf('02-pages');
    const dir = (cut === -1 ? parts.slice(0, -1) : parts.slice(0, cut)).join('/');
    if (dir.includes('/') ? !featureIds.has(dir) : !moduleIds.has(dir))
      throw new Error(`docs/modules/${id}：所在目录没有 module.yaml 或 feature.yaml`);
    return dir;
  };
  for (const e of [...sections, ...pages]) owner(e.id);
  for (const c of changelogs) if (c.id !== 'site' && !featureIds.has(c.id) && !moduleIds.has(c.id))
    throw new Error(`docs/modules/${c.id}/changelog.yaml：所在目录没有 module.yaml 或 feature.yaml`);

  const docs = new Map<string, Doc>();
  const build = (key: string, module: ModuleEntry, feature?: FeatureEntry): Doc => {
    const sec = (n: string) => sections.find((s) => s.id.startsWith(`${key}/${n}-`) && s.id.split('/').length === key.split('/').length + 1);
    const docPages = pages
      .filter((p) => owner(p.id) === key)
      .sort((a, b) => a.data.order - b.data.order || a.id.localeCompare(b.id))
      .map((p, i) => ({
        ...p,
        anchor: p.data.anchor ?? `page-${p.id.split('/').pop()!.replace(/^\d+-/, '')}`,
        number: i + 1,
      }));
    const changelog = [...(changelogs.find((c) => c.id === key)?.data.entries ?? [])].sort(compareEntries);
    const overview = sec('01'), limits = sec('03'), source = sec('04');
    return {
      key,
      kind: feature ? 'feature' : 'module',
      module,
      feature,
      title: feature ? feature.data.title : module.data.name,
      url: feature ? featureUrl(key) : moduleUrl(key),
      head: feature ? feature.data : module.data,
      overview,
      pages: docPages,
      limits,
      source,
      changelog,
      version: changelog.find((e) => e.version)?.version,
      updated: changelog[0]?.date,
      hasContent: Boolean(overview || limits || docPages.length),
    };
  };
  for (const m of modules) {
    docs.set(m.id, build(m.id, m));
    for (const f of features.filter((f) => f.id.startsWith(m.id + '/'))) docs.set(f.id, build(f.id, m, f));
  }
  for (const f of features) if (!moduleIds.has(f.id.split('/')[0]))
    throw new Error(`docs/modules/${f.id}/feature.yaml：上级目录没有 module.yaml`);
  const site = [...(changelogs.find((c) => c.id === 'site')?.data.entries ?? [])].sort(compareEntries);
  return { modules, features, docs, site };
}

export const loadSpec = () => (cache ??= loadAll());

export async function getDoc(key: string) {
  const doc = (await loadSpec()).docs.get(key);
  if (!doc) throw new Error(`找不到文档 ${key}`);
  return doc;
}

export async function featuresOf(moduleId: string) {
  const { docs } = await loadSpec();
  return [...docs.values()].filter((d) => d.kind === 'feature' && d.module.id === moduleId);
}

/** 模块状态：主文档或任一专题有正文即视为「有需求文档」 */
export async function moduleStatus(moduleId: string) {
  const main = await getDoc(moduleId);
  const feats = await featuresOf(moduleId);
  const filled = main.hasContent || feats.some((f) => f.hasContent);
  return { main, feats, filled };
}

/** 全站最近更新：合并所有模块 / 专题的版本记录 */
export async function recentUpdates(limit = 8) {
  const { docs, site } = await loadSpec();
  const all = [...docs.values()].flatMap((d) => d.changelog.map((e) => ({ ...e, doc: d as Doc | undefined })));
  all.push(...site.map((e) => ({ ...e, doc: undefined })));
  return all.sort(compareEntries).slice(0, limit);
}

/** 解析跨模块引用：'project'、'project/workflow'、'project/workflow#page-task-detail' */
export async function resolveRef(to: string) {
  const [key, hash] = to.split('#');
  const doc = (await loadSpec()).docs.get(key);
  if (!doc) throw new Error(`<Ref to="${to}">：找不到文档 ${key}`);
  if (!hash) return { href: doc.url, title: doc.title, doc };
  const page = doc.pages.find((p) => p.anchor === hash);
  const fixed: Record<string, string> = {
    'section-overview': '模块概览', 'section-pages': '页面功能', 'section-limits': '限制与待确认', 'section-source': '来源与更新',
  };
  if (fixed[hash] && doc.head.sections && !doc.head.sections.some((section) => `section-${section}` === hash))
    throw new Error(`<Ref to="${to}">：${key} 未展示章节 #${hash}`);
  if (!page && !fixed[hash]) {
    // 页面内的小节锚点：在正文里查找 id
    const bodies = [doc.overview, doc.limits, doc.source, ...doc.pages].map((e) => liveBody(e?.body)).join('\n');
    if (!new RegExp(`id=["']${hash}["']`).test(bodies)) throw new Error(`<Ref to="${to}">：${key} 中没有锚点 #${hash}`);
  }
  return { href: `${doc.url}#${hash}`, title: page ? page.data.title : fixed[hash] ?? hash, doc };
}

/** 扫描正文中的原型引用（<Prototype src> 与原始 <iframe src>），生成原型索引 */
export async function prototypeIndex() {
  const { docs } = await loadSpec();
  const found = new Map<string, { src: string; titles: Set<string>; usedIn: { doc: Doc; anchor: string; label: string }[] }>();
  for (const doc of docs.values()) {
    const items: [string | undefined, string, string][] = [
      [doc.overview?.body, 'section-overview', '模块概览'],
      ...doc.pages.map((p) => [p.body, p.anchor, `页面 ${p.number}｜${p.data.title}`] as [string | undefined, string, string]),
      [doc.limits?.body, 'section-limits', '限制与待确认'],
    ];
    for (let [body, anchor, label] of items) {
      if (!body) continue;
      body = liveBody(body);
      const re = /<(?:Prototype|iframe)\b[^>]*?\bsrc=["']([^"']+)["'][^>]*?>/g;
      for (const m of body.matchAll(re)) {
        const src = m[1].replace(/&amp;/g, '&');
        const title = /\btitle=["']([^"']+)["']/.exec(m[0])?.[1];
        const item = found.get(src) ?? { src, titles: new Set(), usedIn: [] };
        if (title) item.titles.add(title);
        if (!item.usedIn.some((u) => u.doc === doc && u.anchor === anchor)) item.usedIn.push({ doc, anchor, label });
        found.set(src, item);
      }
    }
  }
  return [...found.values()].sort((a, b) => a.src.localeCompare(b.src));
}

/** 公共业务规则被哪些文档引用（扫描 <Rule id="…">） */
export async function ruleUsages(ruleId: string) {
  const { docs } = await loadSpec();
  const re = new RegExp(`<Rule\\b[^>]*\\bid=["']${ruleId}["']`);
  const out: { doc: Doc; anchor: string; label: string }[] = [];
  for (const doc of docs.values()) {
    if (re.test(liveBody(doc.overview?.body))) out.push({ doc, anchor: 'section-overview', label: '模块概览' });
    for (const p of doc.pages) if (re.test(liveBody(p.body))) out.push({ doc, anchor: p.anchor, label: `页面 ${p.number}｜${p.data.title}` });
    if (re.test(liveBody(doc.limits?.body))) out.push({ doc, anchor: 'section-limits', label: '限制与待确认' });
  }
  return out;
}

/* ---------- 导航 ---------- */

export interface TreeGroup { type: 'group'; name: string; path: string; order: number; children: TreeNode[] }
export interface TreeDoc { type: 'doc'; doc: Doc; order: number }
export type TreeNode = TreeGroup | TreeDoc;

/** 模块需求目录树：由各功能专题 feature.yaml 的 group（「/」分隔多级）自动生成 */
export async function moduleTree(moduleId: string): Promise<TreeNode[]> {
  const root: TreeNode[] = [];
  for (const f of await featuresOf(moduleId)) {
    const order = f.feature!.data.order;
    let level = root;
    let path = '';
    for (const name of (f.feature!.data.group ?? '').split('/').map((s) => s.trim()).filter(Boolean)) {
      path = path ? `${path}/${name}` : name;
      let g = level.find((n): n is TreeGroup => n.type === 'group' && n.name === name);
      if (!g) level.push((g = { type: 'group', name, path, order, children: [] }));
      g.order = Math.min(g.order, order);
      level = g.children;
    }
    level.push({ type: 'doc', doc: f, order });
  }
  const sort = (nodes: TreeNode[]) => {
    nodes.sort((a, b) => a.order - b.order);
    for (const n of nodes) if (n.type === 'group') sort(n.children);
  };
  sort(root);
  return root;
}

export const treeHas = (n: TreeNode, key?: string): boolean =>
  !!key && (n.type === 'doc' ? n.doc.key === key : n.children.some((c) => treeHas(c, key)));
export const treeCount = (n: TreeNode): number => (n.type === 'doc' ? 1 : n.children.reduce((s, c) => s + treeCount(c), 0));

export interface Crumb { label: string; href?: string }
/** 面包屑：Product Spec / 模块 / 目录…（与二级导航的目录一致） */
export function docCrumbs(doc: Doc): Crumb[] {
  const crumbs: Crumb[] = [{ label: 'Product Spec', href: '/' }, { label: doc.module.data.name, href: moduleUrl(doc.module.id) }];
  for (const g of (doc.feature?.data.group ?? '').split('/').map((s) => s.trim()).filter(Boolean)) crumbs.push({ label: g });
  return crumbs;
}

export interface TocNode { href: string; label: string; num?: string; children?: TocNode[] }

const cn = ['零', '一', '二', '三', '四', '五', '六', '七', '八', '九', '十'];
export const cnNum = (n: number) => (n <= 10 ? cn[n] : n < 20 ? '十' + cn[n - 10] : n < 100 ? cn[Math.floor(n / 10)] + '十' + (n % 10 ? cn[n % 10] : '') : String(n));
