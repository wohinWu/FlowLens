(() => {
  const fallbackCopy = (text) => {
    const active = document.activeElement;
    const selection = window.getSelection();
    const ranges = selection
      ? Array.from({ length: selection.rangeCount }, (_, i) => selection.getRangeAt(i).cloneRange())
      : [];
    const field = document.createElement('textarea');
    field.value = text;
    field.setAttribute('readonly', '');
    field.style.cssText = 'position:fixed;left:-9999px;top:0';
    document.body.append(field);
    try {
      field.select();
      if (!document.execCommand('copy')) throw new Error('Copy unavailable');
    } finally {
      field.remove();
      active?.focus({ preventScroll: true });
      if (selection) {
        selection.removeAllRanges();
        ranges.forEach((range) => selection.addRange(range));
      }
    }
  };

  document.querySelectorAll('.spec-prompts pre').forEach((pre) => {
    const code = pre.querySelector('code');
    if (!code || pre.closest('.prompt-block')) return;

    let heading = pre.previousElementSibling;
    while (heading && !heading.matches('h3, h4')) heading = heading.previousElementSibling;
    const title = heading?.textContent?.trim() || 'Prompt';
    const block = document.createElement('div');
    block.className = 'prompt-block';
    const toolbar = document.createElement('div');
    toolbar.className = 'prompt-toolbar';
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'prompt-copy';
    button.textContent = '复制';
    button.setAttribute('aria-label', `复制「${title}」Prompt`);
    const status = document.createElement('span');
    status.setAttribute('role', 'status');
    status.style.cssText = 'position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)';

    pre.before(block);
    toolbar.append(button, status);
    block.append(toolbar, pre);
    button.addEventListener('click', async () => {
      button.disabled = true;
      status.textContent = '';
      const text = code.textContent || '';
      try {
        try {
          if (!navigator.clipboard?.writeText) throw new Error('Clipboard unavailable');
          await navigator.clipboard.writeText(text);
        } catch {
          fallbackCopy(text);
        }
        button.textContent = '已复制';
        status.textContent = `已复制「${title}」Prompt`;
      } catch {
        button.textContent = '复制失败，请重试';
        status.textContent = '复制失败，请重试或手动选择文本复制';
      }
      window.setTimeout(() => {
        button.textContent = '复制';
        button.disabled = false;
      }, 1800);
    });
  });
})();
