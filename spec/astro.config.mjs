// @ts-check
import { defineConfig } from 'astro/config';
import mdx from '@astrojs/mdx';
import { unified } from '@astrojs/markdown-remark';
import staticHtmlRoutes from './integrations/static-html-routes.mjs';
import remarkPlantuml from './src/lib/remark-plantuml.mjs';
import rehypeTableWrap from './src/lib/rehype-table-wrap.mjs';

// 需求内容在 docs/（Markdown / MDX / YAML），由 src/ 渲染；HTML 原型在 public/，原样发布。
export default defineConfig({
  output: 'static',
  // /modules/project/workflow → modules/project/workflow.html，与 Vercel cleanUrls 及原型地址风格一致
  build: { format: 'file' },
  server: { port: 4321, host: '127.0.0.1' },
  // .md 与 .mdx 用同一组设置：不自动改写中文引号；PlantUML 代码块渲染为源码折叠块；表格外包 .table-wrap
  markdown: { processor: unified({ smartypants: false, remarkPlugins: [remarkPlantuml], rehypePlugins: [rehypeTableWrap] }) },
  integrations: [
    mdx({ extendMarkdownConfig: false, gfm: true, smartypants: false, remarkPlugins: [remarkPlantuml], rehypePlugins: [rehypeTableWrap] }),
    staticHtmlRoutes(),
  ],
});
