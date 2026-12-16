// 检查构建产物 dist/ 中所有站内链接与资源：文件是否存在、#锚点是否存在。
// 用法：pnpm verify（构建 + 检查），或构建后单独 pnpm check:links
// 外链（https://）只列出不检查；JS 运行时才创建的 id（如 {id:'wf-arrow'}）也算有效。
import { readdirSync, readFileSync, existsSync, statSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../dist/', import.meta.url));
if (!existsSync(root)) {
  console.error('dist/ 不存在，请先执行 pnpm build');
  process.exit(1);
}
const files = [];
(function walk(dir) {
  for (const name of readdirSync(dir)) {
    const full = path.join(dir, name);
    if (statSync(full).isDirectory()) walk(full);
    else if (/\.(html|js|css)$/.test(name)) files.push(full);
  }
})(root);

const urlOf = (file) => {
  const rel = '/' + path.relative(root, file).split(path.sep).join('/');
  return rel.replace(/\/index\.html$/, '/').replace(/\.html$/, '') || '/';
};
// 站内 URL → dist 文件（兼容 cleanUrls：/a → a.html、/a/ → a/index.html）
const fileOf = (pathname) => {
  const p = decodeURIComponent(pathname);
  for (const c of [p, `${p}.html`, path.posix.join(p, 'index.html')]) {
    const f = path.join(root, c);
    if (existsSync(f) && statSync(f).isFile()) return f;
  }
  return null;
};
const idCache = new Map();
const idsOf = (file) => {
  if (!idCache.has(file)) {
    const text = readFileSync(file, 'utf8');
    idCache.set(file, new Set([...text.matchAll(/\sid=["']?([^"'\s>]+)["'\s>]|\bid\s*[:=]\s*["']([\w-]+)["']/g)].map((m) => m[1] || m[2])));
  }
  return idCache.get(file);
};

const patterns = [
  /(?:href|src)\s*=\s*["']([^"']+)["']/g,
  /url\(\s*["']?([^"')]+)["']?\s*\)/g,
  /["'`]([\w./-]+\.(?:html|js|css|png|jpe?g|svg|gif|webp)(?:[?#][^"'`]*)?)["'`]/g,
];
const missing = [];
const external = new Set();
let checked = 0;

for (const file of files) {
  // <pre>/<code> 里是示例代码，不算链接
  const text = readFileSync(file, 'utf8').replace(file.endsWith('.html') ? /<(pre|code)\b[\s\S]*?<\/\1>/g : /$^/, '');
  const rel = path.relative(root, file);
  const base = new URL(urlOf(file), 'http://site');
  const refs = new Set();
  for (const re of patterns) for (const m of text.matchAll(re)) refs.add(m[1].replace(/&(amp|#38|#x26);/gi, '&'));
  for (const ref of refs) {
    if (/^(https?:)?\/\//.test(ref)) { external.add(ref.split('#')[0]); continue; }
    if (/^(data:|mailto:|javascript:|blob:|about:)/.test(ref) || /\$\{|'\s*\+|\+\s*'/.test(ref)) continue;
    checked++;
    const u = new URL(ref, base);
    const target = ref.startsWith('#') ? file : fileOf(u.pathname);
    if (!target) { missing.push(`${rel}: 找不到 ${ref}`); continue; }
    const hash = decodeURIComponent(u.hash.slice(1));
    if (hash && target.endsWith('.html') && !idsOf(target).has(hash))
      missing.push(`${rel}: ${ref} 的锚点 #${hash} 不存在`);
  }
}

console.log(`扫描 dist/ 下 ${files.length} 个文件，检查 ${checked} 处站内引用。`);
if (external.size) console.log(`外部链接（未检查）：\n  ${[...external].sort().join('\n  ')}`);
if (missing.length) {
  console.error(`\n失效引用 ${missing.length} 处：\n  ${missing.join('\n  ')}`);
  process.exit(1);
}
console.log('站内引用与锚点全部有效。');
