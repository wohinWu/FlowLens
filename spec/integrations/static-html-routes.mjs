// 仅作用于 `astro dev`：让开发服务器的路由与线上（Vercel cleanUrls / GitHub Pages）及 `astro preview` 一致。
//   /            -> /index.html
//   /create-task -> /create-task.html（public/ 下存在同名 .html 时）
// 查询参数与 hash 原样保留。生产构建不受影响（public/ 原样复制到 dist/）。
import { existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

export default function staticHtmlRoutes() {
  return {
    name: 'static-html-routes',
    hooks: {
      'astro:server:setup': ({ server }) => {
        const publicDir = server.config.publicDir || fileURLToPath(new URL('../public/', import.meta.url));
        server.middlewares.use((req, _res, next) => {
          if (!req.url || (req.method !== 'GET' && req.method !== 'HEAD')) return next();
          const q = req.url.indexOf('?');
          const pathname = q === -1 ? req.url : req.url.slice(0, q);
          const search = q === -1 ? '' : req.url.slice(q);
          let target = null;
          if (pathname === '/') target = '/index.html';
          else if (/^\/[\w-]+(\/[\w-]+)*\/?$/.test(pathname)) {
            const candidate = pathname.replace(/\/$/, '') + '.html';
            if (existsSync(path.join(publicDir, decodeURIComponent(candidate)))) target = candidate;
          }
          if (target) req.url = target + search;
          next();
        });
      },
    },
  };
}
