---
title: 需求文档编写规范
order: 2
status: 已启用
summary: 目录约定、PRD 模板、组件写法与常见维护操作。新增或修改需求时必须遵循。
---

### 信息架构

<div class="table-wrap"><table>
<thead><tr><th>层级</th><th>位置</th><th>说明</th></tr></thead>
<tbody>
<tr><td>一级产品模块</td><td><code>docs/modules/&lt;模块id&gt;/module.yaml</code></td><td>以 <code>docs/modules/</code> 下的目录为准。新增一级模块须经产品负责人确认。</td></tr>
<tr><td>模块主文档</td><td><code>docs/modules/&lt;模块id&gt;/</code> 下的四部分文件</td><td>模块定位、整体结构、模块级页面与限制。</td></tr>
<tr><td>功能专题</td><td><code>docs/modules/&lt;模块id&gt;/&lt;专题id&gt;/feature.yaml</code></td><td>需要独立评审、独立版本的功能（如工作流）。结构与模块主文档相同。</td></tr>
<tr><td>页面</td><td><code>…/02-pages/NN-&lt;页面id&gt;.mdx</code></td><td>一个页面一个文件，可含多个功能点。</td></tr>
<tr><td>HTML 原型</td><td><code>public/prototypes/&lt;模块id&gt;/*.html</code></td><td>可独立访问。地址一旦被需求或外部引用就不要再改。</td></tr>
<tr><td>公共业务规则</td><td><code>docs/rules/&lt;规则id&gt;.md</code></td><td>跨页面、跨模块共用，只维护一份。</td></tr>
<tr><td>公共规范</td><td><code>docs/standards/</code></td><td>UX/UI 规范与本规范，不属于产品模块。</td></tr>
<tr><td>版本记录</td><td>各文档目录的 <code>changelog.yaml</code>；站点变更在 <code>docs/changelog.yaml</code></td><td>页面上的版本号、更新日期、首页「最近更新」全部取自这里。</td></tr>
<tr><td>需求元数据</td><td>各文档目录的 <code>requirements.yaml</code>；模块代码在 <code>module.yaml</code> 的 <code>code</code></td><td>需求 ID、验收用例 ID、原型关联、实现目标实现状态。见<a href="/standards/requirement-metadata">需求 ID 与元数据规范</a>。</td></tr>
<tr><td>开发任务与验收报告</td><td><code>delivery/</code>；模板在 <code>docs/templates/agent/</code></td><td>Agent 开发与验收的记录，见<a href="/standards/agent-guide">Agent 使用规范</a>。不进入站点。</td></tr>
</tbody></table></div>

### 导航

<div class="table-wrap"><table>
<thead><tr><th>层级</th><th>位置</th><th>内容来源</th></tr></thead>
<tbody>
<tr><td>一级：产品模块</td><td>最左侧</td><td>各模块的 <code>module.yaml</code>（name、order）</td></tr>
<tr><td>二级：模块需求目录</td><td>一级右侧</td><td>「模块介绍」= 模块主文档；需求文档按 <code>feature.yaml</code> 的 <code>group</code> 归入目录（多级用「/」），只展开当前文档所在目录</td></tr>
<tr><td>三级：本页目录</td><td>页面右侧（窄屏收起为「本页目录」按钮）</td><td>四部分结构与 <code>02-pages</code> 的页面标题自动生成</td></tr>
<tr><td>全局资源</td><td>一级底部</td><td>公共规范、公共业务规则、原型索引、版本记录</td></tr>
</tbody></table></div>

二级菜单只放文档入口，页面章节留在右侧本页目录。目录中只有一份文档时，以目录名直接打开该文档；有多份时展开目录。完整文档标题保留在正文，菜单不重复显示版本、文档数量与说明。

面包屑为「Product Spec / 模块 / 目录」，与二级目录一致。导航全部由配置生成，新增目录只需在 <code>feature.yaml</code> 填写 <code>group</code>，不要改 <code>src/</code>。

### 四部分文档结构

每份文档（模块主文档或功能专题）由以下文件组成，缺失的部分在页面上显示「待补充」：

<div class="table-wrap"><table>
<thead><tr><th>部分</th><th>文件</th><th>内容</th></tr></thead>
<tbody>
<tr><td>01 模块概览</td><td><code>01-overview.mdx</code></td><td>模块定位、功能目标、功能结构图、整体业务流程图、模块之间的关联</td></tr>
<tr><td>02 页面功能</td><td><code>02-pages/*.mdx</code></td><td>页面功能目标、关键业务逻辑、关键交互逻辑、字段和状态定义、关键交互路径、极值与异常处理、对应原型入口</td></tr>
<tr><td>03 限制与待确认</td><td><code>03-limits.mdx</code></td><td>业务限制、权限边界、默认规则、异常情况、待确认事项</td></tr>
<tr><td>04 来源与更新</td><td><code>module.yaml</code> / <code>feature.yaml</code> 的 <code>sources</code>、<code>changelog.yaml</code>、可选 <code>04-source.mdx</code></td><td>需求来源、版本记录、修改时间、变更说明（自动生成）、维护说明</td></tr>
</tbody></table></div>

模板在 `docs/templates/`。示例模块（`docs/modules/example/`）演示了四部分、需求 ID、验收用例、原型与公共规则的完整写法，可对照参考；开始自己的项目后可整体删除。

如文档只需展示部分章节，可在 `module.yaml` 或 `feature.yaml` 的 `sections` 中选填 `overview`、`pages`、`limits`、`source`。正文和本页目录使用同一配置，未配置时沿用四部分结构。

单页专题可设置 `tocLayout: flat`，将功能点直接列在本页目录中。

### 实现截图与 HTML 原型

每个功能点应配能说明对应界面、入口或状态的截图。可复用确实展示同一界面的配图。没有对应实拍时，在功能点下标记「截图待补」。

1. **按现有实现补写的文档**（产品已上线，反推需求）：在 `02 页面功能` 的对应功能点插入真实产品截图，展示正文涉及的界面、操作结果或关键状态。优先复用能说明同一界面的截图。截图与正文有出入时，在对应功能点注明差异；需要产品裁定的，记入 `03 限制与待确认`。
2. **已有 HTML 原型的需求**（先做原型再开发）：实现后，保留原 HTML 嵌入、交互和访问地址，在同一功能点紧接原型放「验收截图」。截图取自实际验收环境，并关联对应的验收用例 ID（如已登记）。没有取得验收证据时，原型照常保留，截图待补。

截图放在 `public/assets/<模块id>/` 下，专题可用子目录。图注简短说明画面展示的状态；截图来源与版本或日期可集中记在 `04 来源与更新`，验收截图也可在对应报告中记录。

### 常用操作（命令）

<div class="table-wrap"><table>
<thead><tr><th>要做的事</th><th>命令</th></tr></thead>
<tbody>
<tr><td>新增一级模块</td><td><code>pnpm new module &lt;模块id&gt; &lt;名称&gt;</code></td></tr>
<tr><td>在模块下新增功能专题</td><td><code>pnpm new feature &lt;模块id&gt;/&lt;专题id&gt; &lt;名称&gt;</code></td></tr>
<tr><td>新增页面</td><td><code>pnpm new page &lt;模块id&gt;[/&lt;专题id&gt;]/&lt;页面id&gt; &lt;页面名称&gt;</code></td></tr>
<tr><td>补建概览 / 限制 / 维护说明</td><td><code>pnpm new section &lt;文档&gt; overview|limits|source</code></td></tr>
<tr><td>新增公共业务规则</td><td><code>pnpm new rule &lt;规则id&gt; &lt;名称&gt; [归属模块id]</code></td></tr>
<tr><td>查看需求上下文（PRD、规则、原型、验收标准）</td><td><code>pnpm spec show &lt;需求ID&gt;</code></td></tr>
<tr><td>列出需求 ID</td><td><code>pnpm spec list [模块id|文档ID]</code></td></tr>
<tr><td>校验需求元数据</td><td><code>pnpm spec lint</code></td></tr>
<tr><td>检查受需求更新影响的开发任务</td><td><code>pnpm spec impact [--tasks &lt;目录&gt;]</code></td></tr>
<tr><td>构建并检查全部链接与锚点（含需求元数据校验）</td><td><code>pnpm verify</code></td></tr>
</tbody></table></div>

导航、首页模块卡片、原型索引、版本记录都根据文件自动生成，不需要修改 `src/` 下的代码。

### 页面正文写法（MDX）

页面标题「页面 N｜名称」由 `order` 自动编号，正文从 `####` 开始。各模块及专题的页面功能点统一使用 `#### 功能点 N｜名称`，每个页面从 1 连续编号。使用原始 HTML 的页面采用同样的标题文字与 `<h4 id="…">`，修改已有标题时保留锚点。功能点按页面中可独立理解的操作或能力划分，标题直接写功能，如「新建任务」「查看任务详情」。可操作的角色、权限和适用状态写在该功能点的业务逻辑里。功能点下的条目用 `#####`。正文可直接使用以下组件，无需 import：

<div class="table-wrap"><table>
<thead><tr><th>组件</th><th>用途</th><th>示例</th></tr></thead>
<tbody>
<tr><td><code>PageContract</code></td><td>页面功能目标与角色路径</td><td><code>&lt;PageContract goal="…" path="角色 → 操作 → 结果" /&gt;</code></td></tr>
<tr><td><code>LogicSummary</code></td><td>业务逻辑 / 交互逻辑摘要</td><td><code>&lt;LogicSummary business="…" interaction="…" /&gt;</code></td></tr>
<tr><td><code>Prototype</code></td><td>嵌入 HTML 原型；一个功能点可放多个</td><td><code>&lt;Prototype src="/prototypes/example/item-list.html" title="图 1｜…" height={720}&gt;说明&lt;/Prototype&gt;</code></td></tr>
<tr><td><code>Rule</code></td><td>引用公共业务规则（不复制正文）</td><td><code>&lt;Rule id="item-title" /&gt;</code></td></tr>
<tr><td><code>Ref</code></td><td>跨模块 / 跨文档引用，目标不存在时构建失败</td><td><code>&lt;Ref to="example#page-item-list" /&gt;</code></td></tr>
<tr><td><code>Todo</code></td><td>标记待补充内容</td><td><code>&lt;Todo note="等待产品确认" /&gt;</code></td></tr>
</tbody></table></div>

PlantUML 源码写成代码块，页面渲染为与原 PRD 相同的「查看 PlantUML 源码」折叠块；需要可视图示时，在代码块前放 HTML 示意图或图片：

<pre><code>```plantuml caption="图示为阅读辅助；下方保留完整 PlantUML 源码。"
@startuml
start
:步骤;
stop
@enduml
```</code></pre>

### 维护规则

1. 只写已确认的需求。未确认的内容保留 `<Todo />` 或写进「待确认事项」，不得编造。需要用户决定时，按[Agent 使用规范](/standards/agent-guide#三必须先反馈的情况)在聊天中提出具体问题和可选方案，不能只写文档后等待；用户在聊天中答复，由 Agent 回写正文、确认记录和相关登记。
2. 每次修改需求内容，都在对应文档的 `changelog.yaml` 最上方追加一条（version、date、note，可附 commit）。不要在别处手写版本号。
3. 同一条业务规则被两处以上使用时，移到 `docs/rules/` 并用 `<Rule>` 引用，不要复制。
4. 页面锚点（`anchor`）一旦被外部引用就不要修改；页面改名只改 `title`。
5. 修改已有 HTML 原型时直接编辑 `public/` 下的文件，保持地址不变。
6. 新增页面、核心功能、验收场景时，在 `requirements.yaml` 登记 ID（`pnpm new page` 会提示下一个可用 ID）。ID 一经提交不改号、不删除、不复用。
7. `targets.<实现目标>.implementation_status` 由研发或产品维护；Agent 验收后可按[元数据规范](/standards/requirement-metadata#验收后回写实现状态)和证据直接回写本次需求、本实现目标的状态。实现目标在 `spec.config.yaml` 中定义：`acceptance: fix` 的目标验收时查漏补缺并复验，`acceptance: report` 的目标只验收、不改产品代码。
8. 提交前执行 `pnpm verify`，确保需求元数据校验通过、构建成功、站内链接与锚点全部有效。
