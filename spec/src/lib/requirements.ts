// 站点显示需求 ID：读取 docs/modules/**/requirements.yaml。
// 定位、标题、锚点规则与命令行（pnpm spec）共用 scripts/spec-lib.mjs，保证网页上标出的位置与 Agent 读到的一致。
// 每次调用都重新读取，开发模式下修改 requirements.yaml 后刷新页面即可看到变化。
import {
  IMPLEMENTATION_TARGETS,
  IMPL_STATUS,
  KINDS,
  acceptanceRows,
  loadSpec as loadRequirements,
  pageAnchor,
  repo,
  requirementStatuses,
  section,
  targetName,
} from '../../scripts/spec-lib.mjs';

export const INDEX_URL = '/requirements';
export { IMPLEMENTATION_TARGETS };

interface StatusView {
  impl: string;
  implLabel: string;
}

export interface ReqView {
  id: string;
  docId: string;
  kind: 'page' | 'function' | 'rule';
  kindLabel: string;
  title: string;
  parent: string | null;
  targets: (StatusView & { id: string })[];
  anchor: string | null;
  href: string;
  prototypes: { url: string; relation: string; scope: string }[];
  acceptance: string[];
  openQuestions: string[];
}
export interface AcView {
  id: string;
  docId: string;
  scenario: string;
  expected: string | null;
  dimension: string;
  covers: string[];
  openQuestions: string[];
  retired: boolean;
}
export interface DocRequirements {
  docId: string;
  key: string; // 'project/workflow' 或 'dynamics'
  url: string;
  reqs: ReqView[];
  acs: AcView[];
  acceptanceAnchor: string | null;
}

/** 全部文档的需求 ID，key 为文档目录（与 src/lib/spec.ts 的 Doc.key 一致） */
export function requirementDocs(): Map<string, DocRequirements> {
  const spec = loadRequirements(repo(null));
  const out = new Map<string, DocRequirements>();
  for (const doc of spec.docs.values()) {
    const rows = acceptanceRows(spec, doc) ?? [];
    const acs: AcView[] = doc.acs.map((a: any) => ({
      id: a.id,
      docId: doc.doc_id,
      scenario: a.scenario,
      expected: rows.find((r: any) => r.scenario === a.scenario)?.expected ?? null,
      dimension: a.dimension,
      covers: a.covers,
      openQuestions: a.open_questions,
      retired: !!a.retired,
    }));
    const reqs: ReqView[] = doc.reqs.map((r: any) => {
      const anchor = pageAnchor(spec, r);
      return {
        id: r.requirement_id,
        docId: doc.doc_id,
        kind: r.kind,
        kindLabel: KINDS[r.kind as keyof typeof KINDS] ?? r.kind,
        title: r.title,
        parent: r.parent ?? null,
        targets: IMPLEMENTATION_TARGETS.map((id: string) => {
          const { implementation_status } = requirementStatuses(r, id);
          return {
            id,
            impl: implementation_status,
            implLabel: IMPL_STATUS[implementation_status as keyof typeof IMPL_STATUS] ?? implementation_status,
          };
        }),
        anchor,
        href: `${doc.url}${anchor ? `#${anchor}` : ''}`,
        prototypes: r.prototypes,
        acceptance: acs.filter((a) => !a.retired && a.covers.includes(r.requirement_id)).map((a) => a.id),
        openQuestions: r.open_questions,
      };
    });
    const src = doc.acceptance_source;
    const acceptanceAnchor = src ? (src.anchor ?? section(spec.src.read(`${doc.dir}/${src.file}`), src)?.anchor ?? null) : null;
    out.set(doc.key, { docId: doc.doc_id, key: doc.key, url: doc.url, reqs, acs, acceptanceAnchor });
  }
  return out;
}

const esc = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

/** 需求 ID 标记（页面标题下、功能点 / 规则标题下共用）。返回 HTML 字符串 */
export function badgeHtml(r: ReqView) {
  const meta = [
    r.kind === 'page' ? IMPLEMENTATION_TARGETS.map((target: string) => `${targetName(target)}：${r.targets.find((x) => x.id === target)?.implLabel ?? '未知'}`).join(' · ') : r.kindLabel,
    r.prototypes.length ? `原型 ${r.prototypes.length}` : '',
    `验收用例 ${r.acceptance.length}`,
    r.openQuestions.length ? `待确认 ${r.openQuestions.join('、')}` : '',
  ].filter(Boolean);
  return (
    `<a class="req-id" href="${INDEX_URL}#${r.id}" title="在需求 ID 索引中查看">${r.id}</a>` +
    `<button type="button" class="req-copy" data-copy="${r.id}" title="复制需求 ID" aria-label="复制需求 ID ${r.id}">复制</button>` +
    `<span class="req-meta">${esc(meta.join(' · '))}</span>`
  );
}

/** 交给 public/spec-req.js 在正文中标注的数据：功能点 / 规则标题下的 ID、验收表的 ID 列 */
export function inlineData(d: DocRequirements | undefined) {
  if (!d) return null;
  return {
    index: INDEX_URL,
    items: d.reqs.filter((r) => r.kind !== 'page' && r.anchor).map((r) => ({ anchor: r.anchor, html: badgeHtml(r) })),
    acceptance: d.acceptanceAnchor
      ? { anchor: d.acceptanceAnchor, rows: Object.fromEntries(d.acs.filter((a) => !a.retired).map((a) => [a.scenario, a.id])) }
      : null,
  };
}
