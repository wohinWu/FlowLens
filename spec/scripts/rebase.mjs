// 构建产物改写：把站内根路径链接（/xxx）改为带子路径的地址（/<base>/xxx），用于部署到子路径。
// 典型场景：GitHub Pages 项目站点 https://<用户>.github.io/<仓库名>/。
// Vercel、自定义域名、<用户>.github.io 用户站点都部署在根路径，不需要执行本脚本。
//
//   pnpm rebase <base> [dist目录]        例：pnpm rebase my-spec（前导 / 可省略；Windows Git Bash 下请省略，否则会被改写成本机路径）
//
// 顺序：pnpm verify（含链接检查）→ pnpm rebase <base> → 上传 dist/。改写后的 dist/ 不能再跑 pnpm check:links。
// 同时会：
//   - 为「X.html 与目录 X/ 并存」的页面补一份 X/index.html，避免静态托管把 /X 当目录处理后 404；
//   - 写入 .nojekyll，避免 GitHub Pages 忽略 _astro/ 目录。
import { copyFileSync, existsSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const [rawBase, distArg] = process.argv.slice(2);
if (rawBase == null) {
  console.error('用法：pnpm rebase <base> [dist目录]，例：pnpm rebase my-spec');
  process.exit(1);
}
const base = ('/' + rawBase.replace(/^\/+|\/+$/g, '')).replace(/^\/$/, '');
const dist = distArg ? path.resolve(distArg) : fileURLToPath(new URL('../dist/', import.meta.url));
if (!existsSync(dist)) {
  console.error(`${dist} 不存在，请先执行 pnpm build`);
  process.exit(1);
}
const marker = path.join(dist, '.rebased');
if (existsSync(marker)) {
  console.error(`dist/ 已按「${readFileSync(marker, 'utf8').trim()}」改写过，请重新构建后再执行`);
  process.exit(1);
}

const all = [];
(function walk(dir) {
  for (const n of readdirSync(dir)) {
    const f = path.join(dir, n);
    if (statSync(f).isDirectory()) walk(f);
    else all.push(f);
  }
})(dist);

// 1. 目录与同名页面并存时补 index.html（与 base 无关，根路径部署也无害）
let indexCopies = 0;
for (const f of all.filter((x) => x.endsWith('.html'))) {
  const dir = f.slice(0, -'.html'.length);
  const idx = path.join(dir, 'index.html');
  if (existsSync(dir) && statSync(dir).isDirectory() && !existsSync(idx)) {
    copyFileSync(f, idx);
    indexCopies++;
  }
}

// 2. 改写根路径链接
let changed = 0;
let refs = 0;
if (base) {
  const B = base;
  const root = '(?!/)'; // 排除 //cdn.example.com 这类协议相对地址
  const rules = [
    // HTML 属性：href="/x"、src='/x'，以及 JSON 字符串里转义过的 href=\"/x\"
    [new RegExp(`\\b(href|src|action|poster|data-src)=(\\\\?["'])/${root}`, 'g'), `$1=$2${B}/`],
    // 内联样式与 CSS：url(/x)
    [new RegExp(`url\\((\\s*["']?)/${root}`, 'g'), `url($1${B}/`],
    // 内联 JSON 中的站内地址字段
    [new RegExp(`("(?:index|url|legacyUrl|href)"\\s*:\\s*")/${root}`, 'g'), `$1${B}/`],
    // Astro define:vars 输出的变量：const legacyUrl = "/…"
    [new RegExp(`(\\b(?:const|let|var)\\s+legacyUrl\\s*=\\s*")/${root}`, 'g'), `$1${B}/`],
  ];
  for (const f of all.filter((x) => /\.(html|css)$/.test(x))) {
    const text = readFileSync(f, 'utf8');
    let n = 0;
    let out = text;
    for (const [re, to] of rules) out = out.replace(re, (...m) => (n++, to.replace(/\$(\d)/g, (_, i) => m[Number(i)] ?? '')));
    if (n) {
      writeFileSync(f, out);
      changed++;
      refs += n;
    }
  }
  // 第 1 步新复制出的 index.html 也要改写
  for (const f of all.filter((x) => x.endsWith('.html'))) {
    const idx = path.join(f.slice(0, -'.html'.length), 'index.html');
    if (existsSync(idx) && !all.includes(idx)) copyFileSync(f, idx);
  }
}

writeFileSync(path.join(dist, '.nojekyll'), '');
writeFileSync(marker, base || '/');
console.log(`子路径：${base || '/（根路径，不改写链接）'}`);
console.log(`改写 ${changed} 个文件中的 ${refs} 处站内地址；补充目录首页 ${indexCopies} 个；已写入 .nojekyll。`);
