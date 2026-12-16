// 导航交互：一级菜单收起；右下角「回到顶部」；右侧本页目录随滚动高亮；窄屏下「目录」抽屉与「本页目录」浮层的开关。
(() => {
  const body = document.body;
  const backdrop = document.querySelector('.nav-backdrop');
  const buttons = [...document.querySelectorAll('[data-toggle]')];
  const setOpen = (name, open) => {
    body.classList.toggle(name + '-open', open);
    buttons.filter((b) => b.dataset.toggle === name).forEach((b) => b.setAttribute('aria-expanded', String(open)));
    const any = body.classList.contains('rail-open') || body.classList.contains('panel-open') || body.classList.contains('toc-open');
    if (backdrop) backdrop.hidden = !any;
  };
  const closeAll = () => { setOpen('rail', false); setOpen('panel', false); setOpen('toc', false); };
  buttons.forEach((b) => b.addEventListener('click', () => {
    const name = b.dataset.toggle;
    const open = !body.classList.contains(name + '-open');
    closeAll();
    setOpen(name, open);
  }));
  backdrop?.addEventListener('click', closeAll);
  document.addEventListener('keydown', (e) => { if (e.key === 'Escape') closeAll(); });
  // 文档可用 h3[data-toc-group] 将功能点归组；未分组的文档保持原目录。
  const toc = document.getElementById('doc-toc');
  const groupedToc = !!document.querySelector('.doc-subsection h3[data-toc-group]');
  const makeBranch = (link, list) => {
    const branch = document.createElement('details');
    const summary = document.createElement('summary');
    summary.style.cssText = 'cursor:pointer;padding:5px 0';
    link.style.cssText = 'display:inline;padding:0;line-height:1.6';
    branch.append(summary, list);
    link.replaceWith(branch);
    summary.append(link);
    return branch;
  };
  toc?.querySelectorAll('a[href^="#"]').forEach((link) => {
    const page = document.getElementById(decodeURIComponent(link.getAttribute('href').slice(1)));
    const section = page?.parentElement;
    if (!section?.matches('.doc-subsection')) return;
    const list = document.createElement('ol');
    let groupList = list;
    section.querySelectorAll('h3[data-toc-group][id], h4[id]').forEach((heading) => {
      const title = heading.textContent.trim();
      const isGroup = heading.matches('h3[data-toc-group]');
      const match = title.match(/^功能点\s*\d+\s*[｜|]\s*(.+)$/);
      if (!isGroup && !match) return;
      const item = document.createElement('li');
      const anchor = document.createElement('a');
      anchor.setAttribute('href', '#' + heading.id);
      anchor.textContent = isGroup ? title : match[1];
      item.append(anchor);
      if (isGroup) {
        list.append(item);
        groupList = document.createElement('ol');
        makeBranch(anchor, groupList);
      } else {
        groupList.append(item);
      }
    });
    if (!list.childElementCount) return;
    if (groupedToc) makeBranch(link, list); else link.after(list);
  });
  // 浮层 / 抽屉中点了链接就收起
  document.querySelectorAll('#doc-toc a, #module-panel a, #site-rail a').forEach((a) => a.addEventListener('click', () => closeAll()));
  // 窗口变宽后不保留浮层状态
  matchMedia('(min-width: 1360px)').addEventListener('change', closeAll);

  matchMedia('(min-width: 741px)').addEventListener('change', closeAll);

  // 一级菜单收起 / 展开：状态挂在 <html>.rail-collapsed，记在 localStorage（Shell 头部会在首屏前恢复）
  const root = document.documentElement;
  const railBtn = document.querySelector('[data-rail-toggle]');
  document.querySelectorAll('.rail-branch > summary').forEach((summary) => {
    summary.addEventListener('click', (event) => {
      if (!root.classList.contains('rail-collapsed') || !matchMedia('(min-width: 741px)').matches) return;
      event.preventDefault();
      railBtn.click();
      summary.parentElement.open = true;
    });
  });
  const syncRail = () => {
    if (!railBtn) return;
    const collapsed = root.classList.contains('rail-collapsed');
    const label = collapsed ? '展开一级菜单' : '收起一级菜单';
    railBtn.setAttribute('aria-label', label);
    railBtn.title = label;
    const text = railBtn.querySelector('.rail-text');
    if (text) text.textContent = collapsed ? '展开菜单' : '收起菜单';
  };
  railBtn?.addEventListener('click', () => {
    const collapsed = root.classList.toggle('rail-collapsed');
    try { localStorage.setItem('spec-rail', collapsed ? 'collapsed' : 'expanded'); } catch (e) {}
    syncRail();
  });
  syncRail();

  // 回到顶部：右下角圆形按钮，滚过一段距离后出现
  const toTop = document.querySelector('.to-top');
  if (toTop) {
    const syncTop = () => toTop.classList.toggle('show', scrollY > Math.min(480, innerHeight * 0.6));
    toTop.addEventListener('click', () => {
      scrollTo({ top: 0, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
    });
    addEventListener('scroll', syncTop, { passive: true });
    addEventListener('resize', syncTop);
    syncTop();
  }

  // 本页目录高亮：取视口顶部以下第一个已越过的章节
  if (!toc) return;
  const links = [...toc.querySelectorAll('a[href^="#"]')];
  const targets = links.map((a) => document.getElementById(decodeURIComponent(a.getAttribute('href').slice(1)))).filter(Boolean);
  // 标题定位后的落点 = 页面 scroll-padding-top + 标题自身 scroll-margin-top；越过落点即视为当前章节
  const pad = () => parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop) || 0;
  const landing = (t) => pad() + (parseFloat(getComputedStyle(t).scrollMarginTop) || 0) + 12;
  let ticking = false;
  let expandedTarget;
  const update = () => {
    ticking = false;
    let current = targets[0];
    for (const t of targets) { if (t.getBoundingClientRect().top <= landing(t)) current = t; else break; }
    if (innerHeight + scrollY >= document.documentElement.scrollHeight - 4) current = targets[targets.length - 1];
    links.forEach((a) => {
      const on = current && a.getAttribute('href') === '#' + current.id;
      a.classList.toggle('active', on);
      if (on) a.setAttribute('aria-current', 'location'); else a.removeAttribute('aria-current');
    });
    toc.querySelectorAll('li').forEach((li) => li.classList.toggle('has-active', !!li.querySelector('a.active')));
    const active = toc.querySelector('a.active');
    if (active && current !== expandedTarget) {
      for (let parent = active.parentElement; parent && parent !== toc; parent = parent.parentElement) {
        if (parent.matches('details')) parent.open = true;
      }
      expandedTarget = current;
    }
    if (active && getComputedStyle(toc).position === 'sticky') {
      const r = active.getBoundingClientRect(), c = toc.getBoundingClientRect();
      if (r.top < c.top || r.bottom > c.bottom) toc.scrollTop += r.top - c.top - c.height / 3;
    }
  };
  const onScroll = () => { if (!ticking) { ticking = true; requestAnimationFrame(update); } };
  addEventListener('scroll', onScroll, { passive: true });
  addEventListener('resize', onScroll);
  addEventListener('hashchange', () => setTimeout(update, 60));
  addEventListener('load', update);
  update();
})();

// 为文档中嵌入的本地 HTML 原型统一补充下载入口。
(() => {
  document.querySelectorAll('.content iframe[src]').forEach((frame) => {
    const url = new URL(frame.getAttribute('src'), location.href);
    if (url.origin !== location.origin || !/\.html?$/i.test(url.pathname)) return;
    const figure = frame.closest('figure');
    const caption = figure?.querySelector('figcaption');
    const container = caption || frame.parentElement;
    if (container.querySelector('[data-prototype-download]')?.getAttribute('href') === url.href) return;
    const link = document.createElement('a');
    link.href = url.href;
    link.download = url.pathname.split('/').pop();
    link.textContent = '下载 HTML';
    link.dataset.prototypeDownload = '';
    link.style.cssText = 'display:inline-block;margin-left:12px';
    if (caption) {
      caption.append(link);
    } else {
      const actions = document.createElement('p');
      actions.style.margin = '8px 0 0';
      link.style.marginLeft = '0';
      actions.append(link);
      frame.after(actions);
    }
  });
})();
