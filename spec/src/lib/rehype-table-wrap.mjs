// Markdown 表格外包一层 .table-wrap（与原 PRD 一致，窄屏可横向滚动）；已包好的原始 HTML 表格不重复处理。
import { visit } from 'unist-util-visit';

export default function rehypeTableWrap() {
  return (tree) => {
    visit(tree, 'element', (node, index, parent) => {
      if (node.tagName !== 'table' || !parent || index === undefined) return;
      const cls = parent.properties?.className;
      if (Array.isArray(cls) && cls.includes('table-wrap')) return;
      parent.children[index] = { type: 'element', tagName: 'div', properties: { className: ['table-wrap'] }, children: [node] };
    });
  };
}
