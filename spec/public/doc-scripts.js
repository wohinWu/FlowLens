// 文档页通用脚本，迁移自原工作流 PRD（v0.20）的两段内联脚本：
// 1) 侧栏目录随滚动高亮；2) UI 截图页签与放大预览。
// 原「每节末尾加返回顶部」已改为全站右下角固定的圆形按钮（见 Shell.astro / spec-nav.js）。
const links = [...document.querySelectorAll('#desktop-toc a')];
const sections = [...document.querySelectorAll('.doc-section')];
const observer = new IntersectionObserver(entries => {
  const visible = entries.filter(e => e.isIntersecting).sort((a,b) => a.boundingClientRect.top - b.boundingClientRect.top);
  if (!visible.length) return;
  const id = visible[0].target.querySelector('h2')?.id;
  links.forEach(a => { a.classList.toggle('active', a.getAttribute('href') === '#' + id); });
}, {rootMargin:'-8% 0px -72% 0px'});
sections.forEach(section => observer.observe(section));
const uiTabs=[...document.querySelectorAll('.ui-preview-tabs [role="tab"]')];
function selectUiTab(tab){uiTabs.forEach(t=>{const active=t===tab;t.setAttribute('aria-selected',String(active));document.getElementById(t.getAttribute('aria-controls')).hidden=!active;});}
uiTabs.forEach((tab,i)=>{tab.addEventListener('click',()=>selectUiTab(tab));tab.addEventListener('keydown',e=>{if(e.key==='ArrowRight'||e.key==='ArrowLeft'){e.preventDefault();const next=uiTabs[(i+(e.key==='ArrowRight'?1:-1)+uiTabs.length)%uiTabs.length];selectUiTab(next);next.focus();}});});
const lightbox=document.getElementById('ui-lightbox');let previousFocus=null;
function closeUi(){lightbox.hidden=true;document.body.style.overflow='';lightbox.querySelector('img').removeAttribute('src');previousFocus?.focus();}
document.querySelectorAll('.ui-image-button').forEach(b=>b.addEventListener('click',()=>{previousFocus=b;lightbox.querySelector('img').src=b.querySelector('img').src;lightbox.hidden=false;document.body.style.overflow='hidden';document.getElementById('ui-close').focus();}));
document.getElementById('ui-close').addEventListener('click',closeUi);lightbox.addEventListener('click',e=>{if(e.target===lightbox)closeUi();});document.addEventListener('keydown',e=>{if(e.key==='Escape'&&!lightbox.hidden)closeUi();if(e.key==='Tab'&&!lightbox.hidden){e.preventDefault();document.getElementById('ui-close').focus();}});
