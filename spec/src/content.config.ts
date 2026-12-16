// 内容集合定义：所有需求内容都在 docs/ 下，按文件路径自动归属到模块 / 功能专题。
// 新增模块、专题、页面只需要加文件，不需要改这里。目录约定见 docs/README.md。
import { defineCollection } from 'astro:content';
import { glob } from 'astro/loaders';
import { z } from 'astro/zod';

const stripExt = ({ entry }: { entry: string }) => entry.replace(/\.(mdx?|ya?ml)$/, '');
const link = z.object({ title: z.string(), url: z.string() });
// 需求来源：url 可省略（如内网仓库路径，只显示文字）
const source = z.object({ title: z.string(), url: z.string().optional(), note: z.string().optional() });

/** 文档头部（模块主文档与功能专题共用，全部可选） */
const docHead = {
  titleHtml: z.string().optional(), // 封面标题，可用 <br>、<em> 强调
  eyebrow: z.string().optional(), // 封面眉标
  summary: z.string().default(''), // 一句话说明（侧栏、首页卡片）
  subtitle: z.string().optional(),
  audience: z.string().optional(),
  heroLinks: z.array(link).default([]),
  note: z.string().optional(),
  thesis: z.array(z.object({ label: z.string(), html: z.string() })).default([]),
  sources: z.array(source).default([]), // 04 需求来源
  sections: z.array(z.enum(['overview', 'pages', 'limits', 'source'])).min(1).optional(),
  tocLayout: z.enum(['nested', 'flat']).optional(),
};

const modules = defineCollection({
  loader: glob({ pattern: '*/module.yaml', base: './docs/modules', generateId: ({ entry }) => entry.split('/')[0] }),
  schema: z.object({
    name: z.string(),
    order: z.number(),
    ...docHead,
    materials: z
      .array(z.object({ title: z.string(), location: z.string(), note: z.string().optional() }))
      .default([]),
  }),
});

const features = defineCollection({
  loader: glob({
    pattern: '*/*/feature.yaml',
    base: './docs/modules',
    generateId: ({ entry }) => entry.replace(/\/feature\.yaml$/, ''),
  }),
  schema: z.object({
    title: z.string(),
    order: z.number().default(99),
    // 二级导航中的目录，多级用「/」分隔，如「工作流」「任务管理/看板」；不填则直接挂在模块下
    group: z.string().optional(),
    ...docHead,
    ownership: z.object({ status: z.string(), note: z.string().optional() }).optional(),
  }),
});

/** 01 概览 / 03 限制与待确认 / 04 来源与更新（维护说明） */
const sections = defineCollection({
  loader: glob({
    pattern: ['**/0{1,3,4}-*.{md,mdx}', '!**/02-pages/**'],
    base: './docs/modules',
    generateId: stripExt,
  }),
});

/** 02 页面功能：一页一个文件 */
const pages = defineCollection({
  loader: glob({ pattern: '**/02-pages/*.{md,mdx}', base: './docs/modules', generateId: stripExt }),
  schema: z.object({
    title: z.string(),
    navTitle: z.string().optional(), // 侧栏目录里的短名称
    order: z.number(),
    anchor: z.string().optional(), // 页面锚点，默认 page-<文件名去掉序号>
  }),
});

const changelogEntry = z.object({
  version: z.string().optional(),
  date: z.coerce.date(),
  commit: z.union([z.string(), z.number()]).transform(String).optional(),
  note: z.string(),
});

/** 版本记录：docs/changelog.yaml（站点）与每个模块 / 专题目录下的 changelog.yaml */
const changelogs = defineCollection({
  loader: glob({
    pattern: ['changelog.yaml', 'modules/**/changelog.yaml'],
    base: './docs',
    generateId: ({ entry }) => (entry === 'changelog.yaml' ? 'site' : entry.replace(/^modules\//, '').replace(/\/changelog\.yaml$/, '')),
  }),
  schema: z.object({ entries: z.array(changelogEntry).default([]) }),
});

/** 公共业务规则：单一来源，各页面用 <Rule id="…" /> 引用 */
const rules = defineCollection({
  loader: glob({ pattern: ['*.{md,mdx}', '!README.md'], base: './docs/rules', generateId: stripExt }),
  schema: z.object({
    title: z.string(),
    owner: z.string().optional(), // 规则归属模块 id
    summary: z.string().default(''),
    updated: z.coerce.date().optional(),
  }),
});

/** 公共 UX/UI 规范、文档编写规范与 Agent 协作规范（全局区域，不属于具体产品模块） */
const standards = defineCollection({
  loader: glob({ pattern: ['*.{md,mdx}', '!README.md'], base: './docs/standards', generateId: stripExt }),
  schema: z.object({
    title: z.string(),
    order: z.number().default(99),
    summary: z.string().default(''),
    status: z.string().optional(),
  }),
});

export const collections = { modules, features, sections, pages, changelogs, rules, standards };
