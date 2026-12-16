// 把 ```plantuml 代码块渲染成与原工作流 PRD 相同的「查看 PlantUML 源码」折叠块。
// 源码原样保留在文档里（单一来源）；如需可视图示，在代码块前放 HTML 示意图或图片。
// 代码块第一行可写 caption：```plantuml caption="图示为阅读辅助；下方保留完整 PlantUML 源码。"
import { visit } from 'unist-util-visit';

export default function remarkPlantuml() {
  return (tree) => {
    visit(tree, 'code', (node) => {
      if (node.lang !== 'plantuml' && node.lang !== 'puml') return;
      const caption = /caption="([^"]*)"/.exec(node.meta ?? '')?.[1];
      const details = {
        type: 'element',
        tagName: 'details',
        properties: { className: ['source'] },
        children: [
          { type: 'element', tagName: 'summary', properties: {}, children: [{ type: 'text', value: '查看 PlantUML 源码' }] },
          {
            type: 'element',
            tagName: 'pre',
            properties: {},
            children: [{ type: 'element', tagName: 'code', properties: {}, children: [{ type: 'text', value: node.value }] }],
          },
        ],
      };
      const children = caption
        ? [{ type: 'element', tagName: 'figcaption', properties: {}, children: [{ type: 'text', value: caption }] }, details]
        : [details];
      node.type = 'plantuml';
      node.data = { hName: 'figure', hProperties: { className: ['visual-block', 'plantuml-block'] }, hChildren: children };
    });
  };
}
