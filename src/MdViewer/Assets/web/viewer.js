// MdViewer — logica della pagina. Comunica con l'host WPF via chrome.webview.
(() => {
  'use strict';

  const host = window.chrome && window.chrome.webview;
  const send = (type, data) => host && host.postMessage(Object.assign({ type }, data || {}));
  const $ = (id) => document.getElementById(id);

  const content = $('content');
  const scroller = $('scroller');
  const tocList = $('toc-list');
  const docBase = $('docbase');
  const systemDark = window.matchMedia('(prefers-color-scheme: dark)');

  let themeSetting = 'system';   // system | light | dark
  let effectiveTheme = 'light';
  let printing = false;
  let renderSeq = 0;

  // ---------- Tema ----------
  function computeTheme() {
    return themeSetting === 'system' ? (systemDark.matches ? 'dark' : 'light') : themeSetting;
  }

  async function applyTheme(force) {
    const t = printing ? 'light' : computeTheme();
    if (t === effectiveTheme && !force) return;
    effectiveTheme = t;
    document.documentElement.dataset.theme = t;
    $('hljs-light').disabled = t === 'dark';
    $('hljs-dark').disabled = t !== 'dark';
    const labels = { system: 'Tema: sistema', light: 'Tema: chiaro', dark: 'Tema: scuro' };
    $('btn-theme').title = labels[themeSetting] + ' (clic per cambiare)';
    await renderMermaid(true);
  }
  systemDark.addEventListener('change', () => applyTheme());

  // ---------- Mermaid ----------
  // Il tema "dark" di Mermaid ha colori troppo cupi (es. torta): si usa "base" con una palette scura
  const DARK_VARIABLES = {
    darkMode: true,
    background: '#0d1117',
    fontFamily: '"Segoe UI", system-ui, sans-serif',
    primaryColor: '#1f3a5f', primaryTextColor: '#e6edf3', primaryBorderColor: '#4493f8',
    secondaryColor: '#3b2a55', secondaryTextColor: '#e6edf3', secondaryBorderColor: '#a371f7',
    tertiaryColor: '#1c2b22', tertiaryTextColor: '#e6edf3', tertiaryBorderColor: '#3fb950',
    lineColor: '#9198a1', textColor: '#e6edf3', mainBkg: '#1f3a5f', nodeBorder: '#4493f8',
    clusterBkg: '#151b23', clusterBorder: '#3d444d', titleColor: '#e6edf3', edgeLabelBackground: '#151b23',
    actorBkg: '#1f3a5f', actorBorder: '#4493f8', actorTextColor: '#e6edf3', actorLineColor: '#9198a1',
    signalColor: '#e6edf3', signalTextColor: '#e6edf3', labelBoxBkgColor: '#1f3a5f', labelTextColor: '#e6edf3',
    loopTextColor: '#e6edf3', noteBkgColor: '#3d3216', noteTextColor: '#e6edf3', noteBorderColor: '#bb8009',
    sectionBkgColor: '#151b23', altSectionBkgColor: '#0d1117', sectionBkgColor2: '#1c2333',
    taskBkgColor: '#1f6feb', taskTextColor: '#ffffff', taskBorderColor: '#4493f8', activeTaskBkgColor: '#8957e5',
    activeTaskBorderColor: '#a371f7', doneTaskBkgColor: '#3d444d', doneTaskBorderColor: '#9198a1',
    gridColor: '#3d444d', todayLineColor: '#f85149',
    pie1: '#4493f8', pie2: '#a371f7', pie3: '#3fb950', pie4: '#d29922', pie5: '#f778ba', pie6: '#39c5cf',
    pie7: '#db6d28', pie8: '#8b949e', pie9: '#2f81f7', pie10: '#bf4b8a', pie11: '#56d364', pie12: '#e3b341',
    pieTitleTextColor: '#e6edf3', pieSectionTextColor: '#0d1117', pieLegendTextColor: '#e6edf3', pieStrokeColor: '#0d1117',
  };

  function mermaidConfig() {
    const dark = effectiveTheme === 'dark';
    return {
      startOnLoad: false,
      securityLevel: 'strict',
      theme: dark ? 'base' : 'default',
      themeVariables: dark ? DARK_VARIABLES : {},
      fontFamily: '"Segoe UI", system-ui, sans-serif',
      flowchart: { htmlLabels: true },
    };
  }

  function escapeHtml(s) {
    return s.replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  }

  async function renderMermaid(rerender) {
    if (typeof mermaid === 'undefined') return;
    const nodes = Array.from(content.querySelectorAll('pre.mermaid'));
    if (nodes.length === 0) return;
    mermaid.initialize(mermaidConfig());
    for (const el of nodes) {
      if (el.dataset.src === undefined) el.dataset.src = el.textContent;
      if (el.hasAttribute('data-processed') && !rerender) continue;
      el.removeAttribute('data-processed');
      el.textContent = el.dataset.src;
      try {
        await mermaid.run({ nodes: [el] });
      } catch (err) {
        const msg = (err && (err.message || err.str)) || String(err);
        el.innerHTML = '<div class="mermaid-error"><b>Errore nel diagramma Mermaid</b><br>' +
          escapeHtml(msg) + '<pre>' + escapeHtml(el.dataset.src) + '</pre></div>';
        el.setAttribute('data-processed', 'error');
      }
    }
    // Mermaid a volte lascia nel body nodi temporanei dopo un errore
    document.querySelectorAll('body > [id^="dmermaid"], body > [id^="d-mermaid"], body > svg[id^="mermaid"]').forEach((n) => n.remove());
  }

  // ---------- Evidenziazione codice ----------
  function highlightCode() {
    if (typeof hljs === 'undefined') return;
    content.querySelectorAll('pre code').forEach((el) => {
      const lang = [...el.classList].find((c) => c.startsWith('language-'));
      const name = lang ? lang.substring(9) : null;
      if (name && hljs.getLanguage(name)) {
        try { hljs.highlightElement(el); } catch { /* ignora */ }
      }
    });
  }

  // ---------- Indice ----------
  let headings = [];

  function buildToc() {
    tocList.innerHTML = '';
    headings = Array.from(content.querySelectorAll('h1, h2, h3, h4')).filter((h) => h.id);
    if (headings.length === 0) {
      tocList.innerHTML = '<li class="empty">Nessun titolo</li>';
      return;
    }
    const minLevel = Math.min(...headings.map((h) => +h.tagName[1]));
    for (const h of headings) {
      const li = document.createElement('li');
      li.className = 'l' + (+h.tagName[1] - minLevel + 1);
      const a = document.createElement('a');
      a.href = '#' + h.id;
      a.textContent = h.textContent;
      a.title = h.textContent;
      a.dataset.target = h.id;
      li.appendChild(a);
      tocList.appendChild(li);
    }
    updateTocCurrent();
  }

  function updateTocCurrent() {
    if (headings.length === 0) return;
    const top = scroller.getBoundingClientRect().top + 24;
    let current = headings[0];
    for (const h of headings) {
      if (h.getBoundingClientRect().top <= top) current = h; else break;
    }
    tocList.querySelectorAll('a.current').forEach((a) => a.classList.remove('current'));
    const link = tocList.querySelector('a[data-target="' + CSS.escape(current.id) + '"]');
    if (link) {
      link.classList.add('current');
      const r = link.getBoundingClientRect(), tr = $('toc').getBoundingClientRect();
      if (r.top < tr.top || r.bottom > tr.bottom) link.scrollIntoView({ block: 'nearest' });
    }
  }

  let tocTick = false;
  scroller.addEventListener('scroll', () => {
    if (tocTick) return;
    tocTick = true;
    requestAnimationFrame(() => { tocTick = false; updateTocCurrent(); });
  });

  tocList.addEventListener('click', (e) => {
    const a = e.target.closest('a');
    if (!a) return;
    e.preventDefault();
    scrollToId(a.dataset.target);
  });

  function setTocVisible(v) {
    document.body.classList.toggle('toc-hidden', !v);
    $('btn-toc').classList.toggle('on', v);
  }

  function scrollToId(id) {
    if (!id) return false;
    let target = document.getElementById(id);
    if (!target) {
      try { target = document.getElementById(decodeURIComponent(id)); } catch { /* ignora */ }
    }
    if (!target || !content.contains(target)) return false;
    target.scrollIntoView({ block: 'start' });
    return true;
  }

  // ---------- Rendering documento ----------
  async function render(msg) {
    const seq = ++renderSeq;
    const prevScroll = scroller.scrollTop;
    console.info('[mdviewer] render', msg.fileName, 'keepScroll=' + !!msg.keepScroll);
    $('empty').hidden = true;
    $('notice').hidden = true;
    docBase.href = msg.base;
    $('doc-title').textContent = msg.fileName;
    $('doc-title').title = msg.filePath;
    document.title = msg.fileName;

    content.innerHTML = msg.html;
    content.querySelectorAll('input[type="checkbox"]').forEach((c) => { c.disabled = true; });
    highlightCode();
    buildToc();
    if (msg.keepScroll) scroller.scrollTop = prevScroll; else scroller.scrollTop = 0;

    await renderMermaid(false);
    if (seq !== renderSeq) return;

    if (msg.keepScroll) scroller.scrollTop = prevScroll;
    else if (msg.anchor) scrollToId(msg.anchor);
    updateTocCurrent();
    send('rendered');
  }

  function showEmpty() {
    content.innerHTML = '';
    tocList.innerHTML = '';
    headings = [];
    $('doc-title').textContent = '';
    $('notice').hidden = true;
    $('empty').hidden = false;
    document.title = 'MdViewer';
  }

  function showNotice(text) {
    const n = $('notice');
    n.textContent = text;
    n.hidden = false;
  }

  // ---------- Link nel documento ----------
  content.addEventListener('click', (e) => {
    const a = e.target.closest('a');
    if (!a) return;
    const raw = a.getAttribute('href');
    if (raw === null) return;
    e.preventDefault();
    if (raw.startsWith('#')) {
      scrollToId(raw.substring(1));
      return;
    }
    let url;
    try { url = new URL(raw, document.baseURI); } catch { return; }
    if (url.protocol === 'mailto:' || ((url.protocol === 'http:' || url.protocol === 'https:') && !url.hostname.endsWith('.mdviewer'))) {
      send('external', { href: url.href });
    } else if (url.protocol === 'https:' && url.hostname === new URL(docBase.href).hostname) {
      send('openLocal', { path: url.pathname, hash: url.hash });
    }
  });

  // Rotellina del mouse: tasto "indietro"
  window.addEventListener('mouseup', (e) => {
    if (e.button === 3) { e.preventDefault(); send('back'); }
  });

  // ---------- Stampa ----------
  async function preparePrint(kind) {
    // Stampa sempre in tema chiaro (diagrammi compresi), poi ripristina
    printing = true;
    await applyTheme();
    send('printReady', { kind });
  }
  async function endPrint() {
    if (!printing) return;
    printing = false;
    await applyTheme();
  }
  window.addEventListener('afterprint', () => endPrint());

  // ---------- Toolbar e menu ----------
  const cmd = (id, fn) => $(id).addEventListener('click', fn);
  cmd('btn-back', () => send('back'));
  cmd('btn-toc', () => {
    const v = document.body.classList.contains('toc-hidden');
    setTocVisible(v);
    send('setToc', { visible: v });
  });
  cmd('btn-open', () => send('open'));
  cmd('empty-open', () => send('open'));
  cmd('btn-find', () => send('find'));
  cmd('btn-zoom-in', () => send('zoom', { delta: 1 }));
  cmd('btn-zoom-out', () => send('zoom', { delta: -1 }));
  cmd('btn-zoom-reset', () => send('zoom', { delta: 0 }));
  cmd('btn-theme', () => {
    const order = ['system', 'light', 'dark'];
    themeSetting = order[(order.indexOf(themeSetting) + 1) % order.length];
    applyTheme();
    send('setTheme', { theme: themeSetting });
  });
  cmd('btn-print', () => send('print'));
  cmd('btn-pdf', () => send('exportPdf'));
  cmd('banner-set', () => send('setDefault'));
  cmd('banner-close', () => { $('banner').hidden = true; send('dismissBanner'); });

  const menu = $('menu');
  cmd('btn-menu', (e) => { e.stopPropagation(); menu.hidden = !menu.hidden; });
  document.addEventListener('click', () => { menu.hidden = true; });
  menu.addEventListener('click', (e) => {
    const b = e.target.closest('button[data-cmd]');
    if (b) send(b.dataset.cmd);
  });

  // ---------- Tastiera ----------
  window.addEventListener('keydown', (e) => {
    const k = e.key.toLowerCase();
    const ctrl = e.ctrlKey || e.metaKey;
    let handled = true;
    if (ctrl && !e.shiftKey && k === 'o') send('open');
    else if (ctrl && !e.shiftKey && k === 'p') send('print');
    else if (ctrl && e.shiftKey && k === 's') send('exportPdf');
    else if (ctrl && !e.shiftKey && k === 's') { /* niente "Salva pagina" */ }
    else if (ctrl && e.shiftKey && k === 't') $('btn-toc').click();
    else if (ctrl && !e.shiftKey && k === 'f') send('find');
    else if (ctrl && k === 'w') send('close');
    else if (k === 'f5' || (ctrl && k === 'r')) send('reload');
    else if (e.altKey && k === 'arrowleft') send('back');
    else if (k === 'escape') { menu.hidden = true; handled = false; }
    else handled = false;
    if (handled) e.preventDefault();
  }, true);

  // Il drop di file lo gestisce l'host (navigazione file:// annullata e convertita in apertura)
  window.addEventListener('dragover', (e) => { e.preventDefault(); e.dataTransfer.dropEffect = 'copy'; });
  window.addEventListener('drop', (e) => {
    e.preventDefault();
    const f = e.dataTransfer.files && e.dataTransfer.files[0];
    if (f && host && host.postMessageWithAdditionalObjects) {
      host.postMessageWithAdditionalObjects({ type: 'dropFile' }, e.dataTransfer.files);
    }
  });

  // ---------- Messaggi dall'host ----------
  host && host.addEventListener('message', async (e) => {
    const msg = e.data || {};
    switch (msg.type) {
      case 'render': await render(msg); break;
      case 'empty': showEmpty(); break;
      case 'notice': showNotice(msg.text); break;
      case 'state':
        if (msg.theme && msg.theme !== themeSetting) { themeSetting = msg.theme; await applyTheme(true); }
        if (typeof msg.toc === 'boolean') setTocVisible(msg.toc);
        if (typeof msg.banner === 'boolean') $('banner').hidden = !msg.banner;
        if (typeof msg.canGoBack === 'boolean') $('btn-back').hidden = !msg.canGoBack;
        if (typeof msg.zoom === 'number') $('btn-zoom-reset').textContent = Math.round(msg.zoom * 100) + '%';
        break;
      case 'preparePrint': await preparePrint(msg.kind); break;
      case 'endPrint': await endPrint(); break;
      case 'scrollTo': scrollToId(msg.anchor); break;
    }
  });

  applyTheme(true).then(() => send('ready'));
})();
