// ---- Notes: tiny rich-text editor (headings, bold/italic/underline/strike, lists, quote, links) ----
// Notes are stored as sanitized HTML. Old plain-text notes are converted on the fly.
const NOTE_TAGS = new Set(['H2', 'H3', 'P', 'DIV', 'B', 'STRONG', 'I', 'EM', 'U', 'S', 'STRIKE', 'DEL', 'UL', 'OL', 'LI', 'BLOCKQUOTE']);
const SAFE_URL = /^(https?:\/\/|mailto:)/i;
const URL_RX = /\bhttps?:\/\/[^\s<>"'\u00a0]+[^\s<>"'.,;:!?)\]\u00a0]/gi;

function cleanNote(html){
  const doc = new DOMParser().parseFromString('<body>' + html, 'text/html');
  const walk = node => {
    let out = '';
    for (const n of node.childNodes) {
      if (n.nodeType === 3) { out += esc(n.nodeValue); continue; }
      if (n.nodeType !== 1) continue;
      const tag = n.tagName;
      if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'IFRAME' || tag === 'OBJECT') continue;
      if (tag === 'BR') { out += '<br>'; continue; }
      const inner = walk(n);
      if (tag === 'A') { const h = (n.getAttribute('href') || '').trim(); out += SAFE_URL.test(h) ? `<a href="${esc(h)}">${inner}</a>` : inner; }
      else if (NOTE_TAGS.has(tag)) { const t = tag.toLowerCase(); out += `<${t}>${inner}</${t}>`; }
      else out += inner;
    }
    return out;
  };
  return walk(doc.body);
}
function linkifyEl(root){
  const w = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, { acceptNode: n => n.parentElement.closest('a') ? NodeFilter.FILTER_REJECT : (URL_RX.test(n.nodeValue) ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_REJECT) });
  const nodes = []; while (w.nextNode()) nodes.push(w.currentNode);
  for (const n of nodes) {
    URL_RX.lastIndex = 0; const frag = document.createDocumentFragment(); let last = 0, m; const s = n.nodeValue;
    while ((m = URL_RX.exec(s))) {
      frag.append(s.slice(last, m.index)); const a = document.createElement('a'); a.href = m[0]; a.textContent = m[0]; frag.append(a); last = m.index + m[0].length;
    }
    frag.append(s.slice(last)); n.replaceWith(frag);
  }
}
const looksHtml = s => /<\/?(p|div|br|h2|h3|ul|ol|li|b|i|u|s|a|strong|em|blockquote|del|strike)[\s>\/]/i.test(s);

// Shared Markdown -> HTML parser. Mirrors NoteMarkdown in Overlays.cs so raw
// Markdown notes render identically in the web UI and the native note window.
// Supported: # / ## / ### headings, **bold**, __bold__, *italic*, _italic_,
// ~~strike~~, - / * / 1. lists, > quotes and [text](url) links.
function mdUrl(raw){
  const u = (raw || '').trim();
  if (!u) return '';
  if (/^[a-z][a-z0-9+.-]*:/i.test(u)) return SAFE_URL.test(u) ? u : '';
  if (u.includes('@') && !u.includes('/')) return 'mailto:' + u;
  if (/^[\w.-]+\.[a-z]{2,}/i.test(u)) return 'https://' + u;
  return '';
}
function mdInline(s){
  const tokens = [];
  s = String(s ?? '').replace(/\[([^\]]+)\]\(([^)\s]+)\)/g, (m, label, url) => {
    const u = mdUrl(url); if (!u) return m;
    tokens.push(`<a href="${esc(u)}">${mdInline(label)}</a>`);
    return `\u0001${tokens.length - 1}\u0002`;
  });
  let out = esc(s);
  out = out.replace(/\*\*\*([^\n*]+?)\*\*\*/g, '<strong><em>$1</em></strong>')
           .replace(/(^|[^\w])___([^\n_]+?)___(?!\w)/g, '$1<strong><em>$2</em></strong>')
           .replace(/\*\*([^\n*]+?)\*\*/g, '<strong>$1</strong>')
           .replace(/(^|[^\w])__([^\n_]+?)__(?!\w)/g, '$1<strong>$2</strong>')
           .replace(/~~([^\n~]+?)~~/g, '<s>$1</s>')
           .replace(/\*([^\n*]+?)\*/g, (m, t) => (!t.trim() || /^\s|\s$/.test(t) ? m : `<em>${t}</em>`))
           .replace(/(^|[^\w])_([^\n_]+?)_(?!\w)/g, (m, pre, t) => (!t.trim() || /^\s|\s$/.test(t) ? m : `${pre}<em>${t}</em>`));
  out = out.replace(/\u0001(\d+)\u0002/g, (_, i) => tokens[+i] || '');
  return out;
}
function markdownToHtml(src){
  const lines = String(src ?? '').replace(/\r\n?/g, '\n').split('\n');
  const out = []; let para = [];
  const flush = () => { if (para.length) { out.push('<p>' + para.map(mdInline).join('<br>') + '</p>'); para = []; } };
  let i = 0;
  while (i < lines.length) {
    const line = lines[i];
    if (!line.trim()) { flush(); i++; continue; }
    let m = line.match(/^\s{0,3}(#{1,3})\s+(.+?)\s*#*\s*$/);
    if (m) { flush(); const tag = m[1].length === 1 ? 'h2' : 'h3'; out.push(`<${tag}>${mdInline(m[2])}</${tag}>`); i++; continue; }
    if (/^\s{0,3}>\s?/.test(line)) {
      flush(); const q = [];
      while (i < lines.length && /^\s{0,3}>\s?/.test(lines[i])) { q.push(lines[i].replace(/^\s{0,3}>\s?/, '')); i++; }
      out.push('<blockquote>' + q.map(mdInline).join('<br>') + '</blockquote>'); continue;
    }
    if (/^\s*[-*+]\s+/.test(line)) {
      flush(); const items = [];
      while (i < lines.length && /^\s*[-*+]\s+/.test(lines[i])) { items.push(lines[i].replace(/^\s*[-*+]\s+/, '')); i++; }
      out.push('<ul>' + items.map(x => `<li>${mdInline(x)}</li>`).join('') + '</ul>'); continue;
    }
    if (/^\s*\d+[.)]\s+/.test(line)) {
      flush(); const items = [];
      while (i < lines.length && /^\s*\d+[.)]\s+/.test(lines[i])) { items.push(lines[i].replace(/^\s*\d+[.)]\s+/, '')); i++; }
      out.push('<ol>' + items.map(x => `<li>${mdInline(x)}</li>`).join('') + '</ol>'); continue;
    }
    para.push(line); i++;
  }
  flush();
  return out.join('');
}
function noteToHtml(s){
  if (!s) return '';
  const html = looksHtml(s) ? cleanNote(s) : markdownToHtml(s);
  const box = document.createElement('div'); box.innerHTML = html; linkifyEl(box); return box.innerHTML;
}
function noteIsEmpty(html){ const b = document.createElement('div'); b.innerHTML = html; return !b.textContent.trim() && !b.querySelector('li'); }
// what gets saved to the database (raw Markdown is converted to sanitized HTML)
function noteForSave(html){
  if (!html) return '';
  const c = cleanNote(looksHtml(html) ? html : markdownToHtml(html));
  return noteIsEmpty(c) ? '' : c;
}

// Links never navigate the app window: open them in the default browser through C#.
document.addEventListener('click', e => {
  const a = e.target.closest('.notes a, .rte a'); if (!a) return;
  e.preventDefault(); const h = a.getAttribute('href'); if (h && SAFE_URL.test(h) && wv) call('openUrl', { url: h });
});

function makeRte(host){
  const B = [['h2', 'heading-2'], ['h3', 'heading-3'], '|', ['bold', 'bold'], ['italic', 'italic'], ['underline', 'underline'], ['strikeThrough', 'strikethrough'], '|', ['ul', 'list'], ['ol', 'list-ordered'], ['quote', 'quote'], '|', ['link', 'link'], ['unlink', 'unlink'], ['clear', 'eraser']];
  const tip = { h2: ['عنوان كبير', 'Heading'], h3: ['عنوان صغير', 'Subheading'], bold: ['عريض', 'Bold'], italic: ['مائل', 'Italic'], underline: ['خط تحت', 'Underline'], strikeThrough: ['شطب', 'Strikethrough'],
    ul: ['قائمة نقط', 'Bullet list'], ol: ['قائمة مرقمة', 'Numbered list'], quote: ['اقتباس', 'Quote'], link: ['رابط', 'Link'], unlink: ['شيل الرابط', 'Remove link'], clear: ['مسح التنسيق', 'Clear formatting'] };
  host.innerHTML = '<div class="rte-box"><div class="rte-bar"></div><div class="rte-link"><input dir="ltr" placeholder="https://"><button type="button" class="pri"></button></div><div class="rte" contenteditable="true" dir="auto"></div></div>';
  const bar = host.querySelector('.rte-bar'), ed = host.querySelector('.rte'), lk = host.querySelector('.rte-link'), lkIn = lk.querySelector('input'), lkBtn = lk.querySelector('button');
  const L = () => S.lang === 'ar' ? 0 : 1;
  const paintBar = () => {
    bar.innerHTML = B.map(b => b === '|' ? '<i></i>' : `<button type="button" data-c="${b[0]}" title="${tip[b[0]][L()]}">${ic(b[1])}</button>`).join('');
    lkBtn.textContent = S.lang === 'ar' ? 'تطبيق' : 'Apply'; ed.dataset.ph = S.lang === 'ar' ? 'اكتب ملاحظاتك هنا…' : 'Write your notes here…';
  };
  let saved = null;
  const keep = () => { const s = getSelection(); if (s.rangeCount && ed.contains(s.anchorNode)) saved = s.getRangeAt(0).cloneRange(); refreshBar(); };
  // Highlight the toolbar buttons whose formatting is active at the cursor/selection.
  const refreshBar = () => {
    if (!ed.contains(getSelection().anchorNode)) return;
    const st = { bold: 'bold', italic: 'italic', underline: 'underline', strikeThrough: 'strikeThrough', ul: 'insertUnorderedList', ol: 'insertOrderedList' };
    let blk = ''; try { blk = (document.queryCommandValue('formatBlock') || '').toLowerCase(); } catch (e) {}
    bar.querySelectorAll('button').forEach(b => {
      const c = b.dataset.c; let on = false;
      try { on = c === 'h2' || c === 'h3' ? blk === c : c === 'quote' ? blk === 'blockquote' : st[c] ? document.queryCommandState(st[c]) : false; } catch (e) {}
      b.classList.toggle('on', !!on);
    });
  };
  const restore = () => { ed.focus(); if (saved) { const s = getSelection(); s.removeAllRanges(); s.addRange(saved); } };
  ed.addEventListener('keyup', keep); ed.addEventListener('mouseup', keep); ed.addEventListener('blur', keep);
  const block = tag => { const cur = (document.queryCommandValue('formatBlock') || '').toLowerCase(); document.execCommand('formatBlock', false, cur === tag ? 'p' : tag); };
  bar.addEventListener('mousedown', e => { if (e.target.closest('button')) e.preventDefault(); }); // keep the selection in the editor
  bar.addEventListener('click', e => {
    const b = e.target.closest('button'); if (!b) return; const c = b.dataset.c; ed.focus(); if (saved && !ed.contains(getSelection().anchorNode)) restore();
    if (c === 'h2' || c === 'h3') block(c); else if (c === 'quote') block('blockquote');
    else if (c === 'ul') document.execCommand('insertUnorderedList'); else if (c === 'ol') document.execCommand('insertOrderedList');
    else if (c === 'clear') { document.execCommand('removeFormat'); document.execCommand('formatBlock', false, 'p'); document.execCommand('unlink'); }
    else if (c === 'link') { keep(); const a = getSelection().anchorNode?.parentElement?.closest('a'); lkIn.value = a ? a.getAttribute('href') : ''; lk.classList.add('on'); lkIn.focus(); lkIn.select(); return; }
    else document.execCommand(c);
    keep();
  });
  const applyLink = () => {
    let u = lkIn.value.trim(); if (u && !/^[a-z][a-z0-9+.-]*:/i.test(u)) u = (u.includes('@') && !u.includes('/') ? 'mailto:' : 'https://') + u;
    lk.classList.remove('on'); restore();
    if (!u || !SAFE_URL.test(u)) return;
    const sel = getSelection(); if (sel.isCollapsed) document.execCommand('insertHTML', false, `<a href="${esc(u)}">${esc(u)}</a>`); else document.execCommand('createLink', false, u);
    keep();
  };
  lkBtn.onclick = applyLink; lkIn.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); applyLink(); } else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); lk.classList.remove('on'); restore(); } });
  ed.addEventListener('keydown', e => { if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); bar.querySelector('[data-c=link]').click(); } });
  ed.addEventListener('paste', e => { // plain text only; a pasted URL becomes a link
    e.preventDefault(); const txt = (e.clipboardData.getData('text/plain') || '').replace(/\r/g, '');
    if (/^https?:\/\/\S+$/i.test(txt.trim())) document.execCommand('insertHTML', false, `<a href="${esc(txt.trim())}">${esc(txt.trim())}</a>&nbsp;`);
    else document.execCommand('insertText', false, txt);
  });
  paintBar();
  return {
    repaint: paintBar,
    set(s){ ed.innerHTML = noteToHtml(s); lk.classList.remove('on'); saved = null; ed.scrollTop = 0; },
    get(){ return noteForSave(ed.innerHTML); },
    focus(){ ed.focus(); }
  };
}
