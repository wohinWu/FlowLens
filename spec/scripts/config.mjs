// 读取 spec.config.yaml：项目名称、线上地址、实现目标（targets）等项目级配置。
// 命令行工具（scripts/*.mjs）与站点（src/）共用这一份配置，改名、换网址、增减实现目标只改 spec.config.yaml。
import { existsSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import yaml from 'js-yaml';

export const CONFIG_FILE = 'spec.config.yaml';

/**
 * 需求库根目录：从当前目录向上找 spec.config.yaml。
 * 独立仓库时是仓库根目录；嵌入项目时是 spec/ 子目录。
 * 构建时本文件会被打包，不能只靠 import.meta.url，找不到时才退回到 scripts/ 的上一级。
 */
export function findRoot() {
  let dir = process.cwd();
  for (;;) {
    if (existsSync(path.join(dir, CONFIG_FILE))) return dir + path.sep;
    const up = path.dirname(dir);
    if (up === dir) break;
    dir = up;
  }
  return fileURLToPath(new URL('../', import.meta.url));
}

export const ROOT = findRoot();

const ACCEPTANCE_MODES = {
  fix: '验收时可在该仓库补齐缺失实现、修复 bug 并复验',
  report: '只验收和记录问题，不修改该仓库的产品代码',
};
export { ACCEPTANCE_MODES };

function fail(msg) {
  throw new Error(`${CONFIG_FILE}：${msg}`);
}

function load() {
  const file = path.join(ROOT, CONFIG_FILE);
  if (!existsSync(file)) fail(`在 ${ROOT} 及其上级目录都找不到配置文件。请在需求库根目录执行命令，或从模板复制 ${CONFIG_FILE}。`);
  let raw;
  try {
    raw = yaml.load(readFileSync(file, 'utf8')) ?? {};
  } catch (e) {
    fail(`YAML 解析失败：${String(e.message).split('\n')[0]}`);
  }
  const project = raw.project ?? {};
  const site = raw.site ?? {};
  const repo = raw.repo ?? {};
  const home = raw.home ?? {};
  const name = String(project.name ?? '').trim();
  if (!name) fail('project.name 不能为空');

  const timezone = site.timezone ?? 'Asia/Shanghai';
  try {
    new Intl.DateTimeFormat('en', { timeZone: timezone });
  } catch {
    fail(`site.timezone「${timezone}」不是有效的时区，例如 Asia/Shanghai、UTC`);
  }

  const layout = raw.layout ?? 'standalone';
  if (!['standalone', 'embedded'].includes(layout)) fail(`layout「${layout}」应为 standalone 或 embedded`);

  const targets = raw.targets ?? [];
  if (!Array.isArray(targets) || !targets.length) fail('targets 至少需要一个实现目标');
  const seen = new Set();
  const outTargets = targets.map((t, i) => {
    const at = `targets[${i}]`;
    if (!t || typeof t !== 'object') fail(`${at} 应为对象`);
    if (!/^[a-z][a-z0-9_-]*$/.test(t.id ?? '')) fail(`${at}.id「${t.id}」应为小写字母开头的英文、数字、下划线或短横线`);
    if (seen.has(t.id)) fail(`${at}.id「${t.id}」重复`);
    seen.add(t.id);
    const acceptance = t.acceptance ?? 'fix';
    if (!Object.hasOwn(ACCEPTANCE_MODES, acceptance)) fail(`${at}.acceptance「${acceptance}」应为 fix 或 report`);
    return { id: t.id, name: t.name ?? t.id, path: t.path ?? '', repo: t.repo ?? '', branch: t.branch ?? '', acceptance, note: t.note ?? '' };
  });

  return {
    project: {
      name,
      // 侧栏品牌方块里显示的字符，默认取名称第一个字
      mark: String(project.mark ?? [...name][0]).slice(0, 2),
      subtitle: project.subtitle ?? 'Product Spec',
      description: project.description ?? '',
      positioning: project.positioning ?? '',
    },
    site: {
      url: String(site.url ?? '').replace(/\/+$/, ''),
      timezone,
      lang: site.lang ?? 'zh-CN',
    },
    repo: { commitUrl: repo.commitUrl ?? '' },
    layout,
    targets: outTargets,
    tasks: Array.isArray(raw.tasks) && raw.tasks.length ? raw.tasks : ['delivery/tasks'],
    home: {
      usage: Array.isArray(home.usage) ? home.usage : [],
      legacyHome: home.legacyHome ?? '',
    },
  };
}

export const config = load();
export const TARGET_IDS = config.targets.map((t) => t.id);
export const targetName = (id) => config.targets.find((t) => t.id === id)?.name ?? id;

/** 站点标题、眉标等处的品牌文字 */
export const brand = {
  name: config.project.name,
  /** 浏览器标题：「项目名｜页面」 */
  title: (page) => `${config.project.name}｜${page}`,
  /** 封面眉标：「项目名 · 区域」 */
  eyebrow: (area) => `${config.project.name.toUpperCase()} · ${area}`,
};

/** HTML 转义：项目名等配置值插入 set:html 位置时使用 */
export const escHtml = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

/** 提交号的链接；未配置 repo.commitUrl 时返回 null（只显示提交号） */
export const commitHref = (commit) => (config.repo.commitUrl && commit ? `${config.repo.commitUrl.replace(/\/?$/, '/')}${commit}` : null);
