# docs/ — 需求内容

站点上的所有需求内容都在这里，按文件自动生成导航与页面。规范见 [standards/prd-guide.md](standards/prd-guide.md)。

```
docs/
├── changelog.yaml         站点结构变更与实现状态回写记录
├── modules/               一级产品模块（每个目录一个模块）
│   └── <模块id>/
│       ├── module.yaml    模块配置（名称、代码、顺序、已有资料）
│       ├── changelog.yaml 模块主文档版本记录
│       ├── requirements.yaml 需求 ID、验收用例 ID、原型关联与实现状态（Agent 读取入口）
│       ├── 01-overview.mdx · 02-pages/ · 03-limits.mdx · 04-source.mdx   （模块主文档，按需创建）
│       └── <专题id>/      功能专题，结构同上，配置文件为 feature.yaml，另有 requirements.yaml
├── rules/                 公共业务规则（一条一个文件）
├── standards/             公共规范（编写规范、需求 ID 与元数据、Agent 使用规范、使用说明、UX/UI）
└── templates/             模板（pnpm new … 从这里复制；agent/ 为开发任务与验收报告模板）
```

项目名称、线上地址、实现目标等配置不在这里，在需求库根目录的 `spec.config.yaml`。
