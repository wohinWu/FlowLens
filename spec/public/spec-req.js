// 在需求正文中标出需求 ID：功能点 / 规则标题下方加 ID 标记，验收场景表格加「验收用例 ID」列。
// 数据由 DocView 从 requirements.yaml 生成（<script id="spec-req-data">），本脚本不修改需求正文，只在显示时补充。
(() => {
  // 复制需求 ID
  document.addEventListener('click', (e) => {
    const b = e.target.closest?.('.req-copy');
    if (!b) return;
    navigator.clipboard?.writeText(b.dataset.copy).then(() => {
      const t = b.textContent;
      b.textContent = '已复制';
      setTimeout(() => (b.textContent = t), 1200);
    });
  });

  const el = document.getElementById('spec-req-data');
  if (!el) return;
  const data = JSON.parse(el.textContent);
  const norm = (s) => s.replace(/\s+/g, ' ').trim();
  const level = (e) => (/^H([1-6])$/.exec(e.tagName) || [])[1];

  // 功能点 / 规则：标题之后插入一行 ID 标记
  for (const item of data.items) {
    const h = document.getElementById(item.anchor);
    if (!h || h.nextElementSibling?.classList.contains('req-badges')) continue;
    const p = document.createElement('p');
    p.className = 'req-badges req-badges-inline';
    p.innerHTML = item.html;
    h.after(p);
  }

  // 验收场景表格：第一列前增加「验收用例 ID」
  const acc = data.acceptance;
  const head = acc && document.getElementById(acc.anchor);
  if (head) {
    const lv = Number(level(head));
    let table = null;
    for (let n = head.nextElementSibling; n && !table; n = n.nextElementSibling) {
      const l = level(n);
      if (l && Number(l) <= lv) break;
      table = n.tagName === 'TABLE' ? n : n.querySelector('table');
    }
    if (table && !table.classList.contains('has-ac-id')) {
      table.classList.add('has-ac-id');
      const th = document.createElement('th');
      th.textContent = '验收用例 ID';
      th.className = 'ac-id-cell';
      table.querySelector('thead tr, tr')?.prepend(th);
      for (const tr of table.querySelectorAll('tbody tr')) {
        const first = tr.querySelector('td');
        if (!first) continue;
        const id = acc.rows[norm(first.textContent)];
        const td = document.createElement('td');
        td.className = 'ac-id-cell';
        if (id) td.id = id;
        if (id) td.innerHTML = `<a class="req-id" href="${data.index}#${id}">${id}</a>`;
        else td.innerHTML = '<span class="pending-tag">未登记</span>';
        tr.prepend(td);
      }
    }
  }

  // 地址带验收用例 ID（#PROJ-WF-AC-021）时，插入后再定位
  const hash = decodeURIComponent(location.hash.slice(1));
  if (hash && !document.querySelector(':target')) document.getElementById(hash)?.scrollIntoView();
})();
