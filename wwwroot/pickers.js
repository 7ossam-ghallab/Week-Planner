// ---- Custom dropdown / date / time pickers ----
// They replace the native controls visually but keep the original <select>/<input> elements (hidden),
// so existing code that reads or writes `.value` keeps working. Popups are appended inside the open
// <dialog> (when there is one) so they stay clickable above the modal.
(() => {
  const syncs = [];
  let cur = null;
  const mk = (tag, cls, html) => { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e; };
  const fire = el => { el.dispatchEvent(new Event('input', { bubbles: true })); el.dispatchEvent(new Event('change', { bubbles: true })); };
  const rtl = () => S.lang === 'ar';
  const word = (ar, en) => rtl() ? ar : en;

  function closePop(){
    if (!cur) return; const c = cur; cur = null;
    c.pop.remove(); c.tr.classList.remove('open');
    document.removeEventListener('pointerdown', c.down, true); document.removeEventListener('keydown', c.key, true);
    window.removeEventListener('resize', c.place); document.removeEventListener('scroll', c.place, true);
  }
  function place(pop, tr){
    const r = tr.getBoundingClientRect(); pop.style.minWidth = pop.classList.contains('list') ? r.width + 'px' : '';
    const w = pop.offsetWidth, h = pop.offsetHeight;
    let top = r.bottom + 6; if (top + h > innerHeight - 8 && r.top - h - 6 > 8) top = r.top - h - 6;
    pop.style.top = Math.max(8, Math.min(top, innerHeight - h - 8)) + 'px';
    pop.style.left = Math.max(8, Math.min(rtl() ? r.right - w : r.left, innerWidth - w - 8)) + 'px';
  }
  function openPop(tr, pop, onKey){
    closePop();
    (tr.closest('dialog[open]') || document.body).appendChild(pop);
    tr.classList.add('open'); place(pop, tr);
    const down = e => { if (!pop.contains(e.target) && !tr.contains(e.target)) closePop(); };
    const key = e => {
      if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); closePop(); tr.focus(); }
      else if (onKey) onKey(e);
    };
    const pl = () => place(pop, tr);
    cur = { pop, tr, down, key, place: pl };
    document.addEventListener('pointerdown', down, true); document.addEventListener('keydown', key, true);
    window.addEventListener('resize', pl); document.addEventListener('scroll', pl, true);
  }
  // Esc / dialog closing must not leave a popup behind (or close the dialog underneath it)
  document.addEventListener('cancel', e => { if (cur) e.preventDefault(); }, true);
  document.addEventListener('close', () => closePop(), true);

  function trigger(el, icon){
    const tr = mk('button', 'pk', `<span class="pk-l"></span>${ic(icon)}`); tr.type = 'button';
    el.before(tr); el.style.display = 'none';
    tr.addEventListener('keydown', e => { if (e.key === 'ArrowDown' && !cur) { e.preventDefault(); tr.click(); } });
    return tr;
  }
  // make `el.value = x` (programmatic) refresh the visible label too
  function hook(el, proto, sync){
    const d = Object.getOwnPropertyDescriptor(proto, 'value');
    Object.defineProperty(el, 'value', { configurable: true, get(){ return d.get.call(this); }, set(v){ d.set.call(this, v); sync(); } });
  }

  // ---------- dropdown ----------
  function selectPicker(sel){
    const tr = trigger(sel, 'chevron-down'), label = tr.firstChild;
    const sync = () => { label.textContent = sel.selectedOptions[0] ? sel.selectedOptions[0].textContent : ''; };
    hook(sel, HTMLSelectElement.prototype, sync); new MutationObserver(sync).observe(sel, { childList: true, subtree: true }); sync(); syncs.push(sync);
    tr.onclick = () => {
      if (cur && cur.tr === tr) return closePop();
      const pop = mk('div', 'pop list'); let hl = Math.max(0, sel.selectedIndex);
      const draw = () => {
        pop.innerHTML = [...sel.options].map((o, i) => `<div class="opt${i === sel.selectedIndex ? ' sel' : ''}${i === hl ? ' hl' : ''}" data-i="${i}">${esc(o.textContent)}${i === sel.selectedIndex ? ic('check') : ''}</div>`).join('');
        const h = pop.querySelector('.hl'); if (h) { if (h.offsetTop < pop.scrollTop) pop.scrollTop = h.offsetTop - 4; else if (h.offsetTop + h.offsetHeight > pop.scrollTop + pop.clientHeight) pop.scrollTop = h.offsetTop + h.offsetHeight - pop.clientHeight + 4; }
      };
      const pick = i => { sel.selectedIndex = i; sync(); fire(sel); closePop(); tr.focus(); };
      pop.addEventListener('click', e => { const o = e.target.closest('.opt'); if (o) pick(+o.dataset.i); });
      pop.addEventListener('pointermove', e => { const o = e.target.closest('.opt'); if (o && +o.dataset.i !== hl) { pop.querySelector('.hl')?.classList.remove('hl'); hl = +o.dataset.i; o.classList.add('hl'); } });
      openPop(tr, pop, e => {
        if (e.key === 'ArrowDown') { e.preventDefault(); hl = Math.min(sel.options.length - 1, hl + 1); draw(); }
        else if (e.key === 'ArrowUp') { e.preventDefault(); hl = Math.max(0, hl - 1); draw(); }
        else if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); e.stopPropagation(); pick(hl); }
      });
      draw(); const s = pop.querySelector('.sel'); if (s) pop.scrollTop = s.offsetTop - pop.clientHeight / 2 + s.offsetHeight / 2; place(pop, tr);
    };
  }

  // ---------- time ----------
  function timePicker(inp){
    const tr = trigger(inp, 'clock'), label = tr.firstChild;
    const parse = () => { const m = /^(\d{1,2}):(\d{2})/.exec(inp.value || ''); return m ? [Math.min(+m[1], 23), Math.min(+m[2], 59)] : null; };
    const sync = () => { const t = parse(); label.textContent = t ? fmt(t[0] * 60 + t[1]) : '--:--'; };
    hook(inp, HTMLInputElement.prototype, sync); sync(); syncs.push(sync);
    tr.onclick = () => {
      if (cur && cur.tr === tr) return closePop();
      let [h, m] = parse() || [new Date().getHours(), 0]; const is12 = S.timeFmt !== '24';
      const hours = is12 ? [...Array(12)].map((_, i) => i + 1) : [...Array(24)].map((_, i) => i);
      const col = (c, items, text) => `<div class="tp-c${c === 'p' ? ' ap' : ''}" data-c="${c}">${items.map(v => `<div class="opt" data-c="${c}" data-v="${v}">${text(v)}</div>`).join('')}</div>`;
      const pop = mk('div', 'pop', `<div class="tp">${col('h', hours, v => is12 ? v : pad(v))}${col('m', [...Array(60).keys()], v => pad(v))}${is12 ? col('p', [0, 1], v => v ? t('pm') : t('am')) : ''}</div>`
        + `<div class="tp-f"><button type="button" data-a="now">${word('دلوقتي', 'Now')}</button><button type="button" data-a="ok" class="pri">${word('تم', 'OK')}</button></div>`);
      const paint = () => {
        const hv = is12 ? (h % 12 || 12) : h;
        pop.querySelectorAll('.opt').forEach(o => { const v = +o.dataset.v, c = o.dataset.c; o.classList.toggle('sel', c === 'h' ? v === hv : c === 'm' ? v === m : v === (h >= 12 ? 1 : 0)); });
      };
      const write = () => { inp.value = `${pad(h)}:${pad(m)}`; fire(inp); paint(); };
      pop.addEventListener('click', e => {
        const o = e.target.closest('.opt'), b = e.target.closest('button[data-a]');
        if (o) { const v = +o.dataset.v, c = o.dataset.c; if (c === 'h') h = is12 ? (v % 12) + (h >= 12 ? 12 : 0) : v; else if (c === 'm') m = v; else h = (h % 12) + (v ? 12 : 0); write(); }
        else if (b) { if (b.dataset.a === 'now') { const n = new Date(); h = n.getHours(); m = n.getMinutes(); write(); center(); } else { closePop(); tr.focus(); } }
      });
      const center = () => pop.querySelectorAll('.tp-c:not(.ap) .sel').forEach(s => { const c = s.parentElement; c.scrollTop = s.offsetTop - c.clientHeight / 2 + s.offsetHeight / 2; });
      openPop(tr, pop, e => {
        if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); closePop(); tr.focus(); }
        else if (e.key === 'ArrowUp' || e.key === 'ArrowDown') { e.preventDefault(); const d = e.key === 'ArrowUp' ? 1 : -1; if (e.shiftKey) m = (m + d * 5 + 60) % 60; else h = (h + d + 24) % 24; write(); center(); }
      });
      paint(); center(); place(pop, tr);
    };
  }

  // ---------- date ----------
  function datePicker(inp){
    const tr = trigger(inp, 'calendar'), label = tr.firstChild;
    const sync = () => { label.textContent = inp.value ? new Intl.DateTimeFormat(loc(), { weekday: 'short', day: 'numeric', month: 'long', year: 'numeric' }).format(parseIso(inp.value)) : '—'; };
    hook(inp, HTMLInputElement.prototype, sync); sync(); syncs.push(sync);
    tr.onclick = () => {
      if (cur && cur.tr === tr) return closePop();
      const base = inp.value ? parseIso(inp.value) : new Date(); let y = base.getFullYear(), mo = base.getMonth(), mode = 'days';
      const pop = mk('div', 'pop cal');
      const draw = () => {
        const min = inp.min || '', sel = inp.value, today = iso(new Date()), L = loc();
        const prev = ic(rtl() ? 'chevron-right' : 'chevron-left'), next = ic(rtl() ? 'chevron-left' : 'chevron-right');
        if (mode === 'months') {
          const mf = new Intl.DateTimeFormat(L, { month: 'long' });
          pop.innerHTML = `<div class="cal-h"><button type="button" data-a="py">${prev}</button><button type="button" class="cal-t" data-a="days">${y}</button><button type="button" data-a="ny">${next}</button></div>`
            + `<div class="cal-m">${[...Array(12)].map((_, i) => `<button type="button" class="${i === mo && y === base.getFullYear() ? 'on' : ''}" data-m="${i}">${mf.format(new Date(y, i, 1))}</button>`).join('')}</div>`;
          return;
        }
        const first = new Date(y, mo, 1), start = weekStart(first), wd = new Intl.DateTimeFormat(L, { weekday: 'short' });
        let cells = [...Array(7)].map((_, i) => `<div class="cal-w">${wd.format(addDays(start, i))}</div>`).join('');
        for (let i = 0; i < 42; i++) {
          const d = addDays(start, i), k = iso(d);
          cells += `<button type="button" class="cal-d${d.getMonth() !== mo ? ' out' : ''}${k === today ? ' today' : ''}${k === sel ? ' sel' : ''}" data-d="${k}"${min && k < min ? ' disabled' : ''}>${d.getDate()}</button>`;
        }
        pop.innerHTML = `<div class="cal-h"><button type="button" data-a="pm">${prev}</button><button type="button" class="cal-t" data-a="months">${new Intl.DateTimeFormat(L, { month: 'long', year: 'numeric' }).format(first)}</button><button type="button" data-a="nm">${next}</button></div>`
          + `<div class="cal-g">${cells}</div><div class="cal-f"><button type="button" data-a="today"${min && today < min ? ' disabled' : ''}>${t('today')}</button><button type="button" data-a="close">${word('إغلاق', 'Close')}</button></div>`;
      };
      const setDay = k => { inp.value = k; fire(inp); closePop(); tr.focus(); };
      pop.addEventListener('click', e => {
        const b = e.target.closest('button'); if (!b) return;
        if (b.dataset.d) return setDay(b.dataset.d);
        if (b.dataset.m) { mo = +b.dataset.m; mode = 'days'; return draw(); }
        const a = b.dataset.a;
        if (a === 'pm') { mo--; if (mo < 0) { mo = 11; y--; } } else if (a === 'nm') { mo++; if (mo > 11) { mo = 0; y++; } }
        else if (a === 'py') y--; else if (a === 'ny') y++; else if (a === 'months') mode = 'months'; else if (a === 'days') mode = 'days';
        else if (a === 'today') return setDay(iso(new Date())); else if (a === 'close') return closePop();
        draw();
      });
      openPop(tr, pop, e => { if (e.key === 'PageUp' || e.key === 'PageDown') { e.preventDefault(); mo += e.key === 'PageUp' ? -1 : 1; if (mo < 0) { mo = 11; y--; } if (mo > 11) { mo = 0; y++; } draw(); } });
      draw(); place(pop, tr);
    };
  }

  document.querySelectorAll('select').forEach(selectPicker);
  document.querySelectorAll('input[type=time]').forEach(timePicker);
  document.querySelectorAll('input[type=date]').forEach(datePicker);
  window.refreshPickers = () => syncs.forEach(f => f());
  window.closePickers = closePop;
})();
