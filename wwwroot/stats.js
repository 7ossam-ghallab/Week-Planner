// ---- Statistics page: ready-made weekly/monthly + custom range, SVG charts, day details ----
let statsMode = 'week', statsStart = '', statsEnd = '', statsRaw = null, statsRawRange = '', statsReady = false;
const statsHidden = new Set();
let statsSelDay = null;

const statsRangeKey = () => statsStart + '|' + statsEnd;
const statsDayCount = () => Math.max(1, Math.round((parseIso(statsEnd) - parseIso(statsStart)) / 86400000) + 1);
const pct = (a, b) => b ? Math.round(a / b * 100) : 0;
const mins = s => Math.max(0, Math.round(s / 60));

function statsSetRange(mode){
  const now = new Date();
  statsMode = mode;
  statsSelDay = null;
  if (mode === 'week') { const s = weekStart(now); statsStart = iso(s); statsEnd = iso(addDays(s, 6)); }
  else if (mode === 'month') { statsStart = iso(new Date(now.getFullYear(), now.getMonth(), 1)); statsEnd = iso(new Date(now.getFullYear(), now.getMonth() + 1, 0)); }
  else {
    const s = $('stStart').value, e = $('stEnd').value;
    if (s && e && s <= e) { statsStart = s; statsEnd = e; }
    else { statsStart = iso(addDays(now, -29)); statsEnd = iso(now); }
  }
  statsSyncControls();
}

function statsSyncControls(){
  $('statsPresets').querySelectorAll('button').forEach(b => b.classList.toggle('on', b.dataset.mode === statsMode));
  $('statsCustom').style.display = statsMode === 'custom' ? '' : 'none';
  if (statsStart) $('stStart').value = statsStart;
  if (statsEnd) $('stEnd').value = statsEnd;
  $('stStart').max = statsEnd || ''; $('stEnd').min = statsStart || '';
}

function openStats(){
  if (!statsReady) { statsReady = true; statsSetRange('week'); }
  applyStatic();
  drawStatsPage();
  loadStats();
}

function drawStatsPage(){
  if (!statsReady) return;
  const L = loc(), df = new Intl.DateTimeFormat(L, { day: 'numeric', month: 'short', year: 'numeric' });
  const rng = `${df.format(parseIso(statsStart))} – ${df.format(parseIso(statsEnd))}`;
  const mode = t(statsMode === 'week' ? 'stRangeWeek' : statsMode === 'month' ? 'stRangeMonth' : 'stRangeCustom');
  $('statsRange').textContent = `${mode} · ${rng}`;
  statsSyncControls();
  const fresh = statsRaw && statsRawRange === statsRangeKey();
  const st = statsCompute(fresh ? statsRaw : { types: [], blocks: [], events: [], timers: [] });
  statsRenderSummary(st);
  statsRenderDaily(st);
  statsRenderTypes(st);
  statsRenderSubs(st);
  statsRenderWeekday(st);
  statsRenderHours(st);
  statsRenderTable(st);
  statsRenderDayDetail(st);
}

async function loadStats(){
  const key = statsRangeKey();
  const r = await call('getStats', { start: statsStart, end: statsEnd });
  if (!r || view !== 'stats' || statsRangeKey() !== key) return;
  statsRaw = r; statsRawRange = key;
  drawStatsPage();
}

function statsCompute(raw){
  const days = [], by = {}, start = parseIso(statsStart), end = parseIso(statsEnd);
  for (let d = new Date(start); d <= end; d = addDays(d, 1)){
    const k = iso(d);
    const day = { date: k, minutes: 0, done: 0, blocks: 0, doneBlocks: 0, cancelled: 0, types: {}, focus: 0,
      appts: { Confirmed: 0, Missed: 0, Skipped: 0, Pending: 0 }, blockList: [], eventList: [] };
    days.push(day); by[k] = day;
  }
  const types = raw.types || [], bmap = {};
  // The statistics range may include types that are not part of the week currently loaded,
  // so make sure every type returned by getStats is resolvable by name/icon/colour.
  types.forEach(x => { tmap[x.id] = x; });
  if (raw.subs) subs = raw.subs;
  const subTotals = {};
  (raw.blocks || []).forEach(b => {
    bmap[b.id] = b;
    const day = by[b.date];
    if (!day) return;
    if (b.status === 'Cancelled') { day.cancelled++; return; }
    const m = b.endMin - b.startMin;
    day.minutes += m; day.blocks++;
    day.types[b.typeId] = (day.types[b.typeId] || 0) + m;
    if (b.subId) { const s = (raw.subs || []).find(x => x.id === b.subId);
      if (s && s.typeId === b.typeId) { const e = subTotals[s.id] ??= { sub: s, minutes: 0, done: 0, blocks: 0 };
        e.minutes += m; e.blocks++; if (b.status === 'Done') e.done += m; } }
    if (b.status === 'Done') { day.done += m; day.doneBlocks++; }
    day.blockList.push(b);
  });
  (raw.events || []).forEach(ev => {
    const b = bmap[ev.blockId]; if (!b || b.status === 'Cancelled') return;
    const day = by[b.date]; if (!day) return;
    const k = ev.status === 'Warned' ? 'Pending' : ev.status;
    if (day.appts[k] != null) day.appts[k]++;
    day.eventList.push({ ...ev, status: k, date: b.date });
  });
  (raw.timers || []).forEach(tm => {
    const day = by[iso(new Date(tm.createdAt))]; if (!day) return;
    const left = tm.status === 'Running' ? Math.max(0, Math.ceil((tm.endsAt - Date.now()) / 1000)) : tm.remainingSec;
    day.focus += Math.max(0, tm.durationSec - left);
  });
  const typeTotals = {}, appts = { Confirmed: 0, Missed: 0, Skipped: 0, Pending: 0 };
  let total = 0, done = 0, blocks = 0, doneBlocks = 0, cancelled = 0, focus = 0, active = 0;
  days.forEach(d => {
    total += d.minutes; done += d.done; blocks += d.blocks; doneBlocks += d.doneBlocks; cancelled += d.cancelled; focus += d.focus;
    if (d.blocks || d.focus) active++;
    Object.entries(d.types).forEach(([id, m]) => typeTotals[id] = (typeTotals[id] || 0) + m);
    Object.keys(appts).forEach(k => appts[k] += d.appts[k]);
  });
  const typeList = Object.entries(typeTotals).sort((a, b) => b[1] - a[1]);
  const busiest = [...days].sort((a, b) => b.minutes - a.minutes)[0];
  let streak = 0;
  const today = iso(new Date());
  let cursor = end < parseIso(today) ? new Date(end) : new Date(today);
  if (cursor > end) cursor = new Date(end);
  while (cursor >= start) {
    const d = by[iso(cursor)];
    if (!d || !(d.blocks || d.focus || d.eventList.length)) break;
    streak++; cursor = addDays(cursor, -1);
  }
  return { raw, days, by, types, typeTotals, typeList, subList: Object.values(subTotals).sort((a, b) => b.minutes - a.minutes), appts, total, done, blocks, doneBlocks, cancelled, focus, active,
    busiest: busiest && busiest.minutes ? busiest : null, streak, avg: total / Math.max(1, days.length) };
}

function statsRenderSummary(st){
  const attended = st.appts.Confirmed, missed = st.appts.Missed, skipped = st.appts.Skipped;
  const den = attended + missed + skipped;
  const cards = [
    ['clock', 'stTotalTime', `${hrs(st.total)} ${t('h')}`, `${t('stDoneTime')}: ${hrs(st.done)} ${t('h')}`],
    ['calendar-clock', 'stBlockCount', st.blocks, `${st.doneBlocks} ${t('stDoneCount')} · ${st.cancelled} ${t('stCancelled')}`],
    ['percent', 'stCompletion', `${pct(st.doneBlocks, st.blocks)}%`, `${t('stAvgDay')}: ${hrs(st.avg)} ${t('h')}`],
    ['timer', 'stFocus', `${mins(st.focus)} ${t('stMinutes')}`, `${st.streak} ${t('stStreak')}`],
    ['check', 'stAttended', den ? `${pct(attended, den)}%` : '—', `${attended} ${t('stAttended')} · ${missed} ${t('stMissed')}`],
    ['trending-up', 'stBusiest', st.busiest ? new Intl.DateTimeFormat(loc(), { weekday: 'short', day: 'numeric' }).format(parseIso(st.busiest.date)) : '—', st.busiest ? `${hrs(st.busiest.minutes)} ${t('h')}` : t('stNoData')]
  ];
  $('statsSummary').innerHTML = cards.map(([icon, k, v, sub]) =>
    `<div class="sc ssc"><span>${ic(icon)} ${t(k)}</span><b>${v}</b><em>${sub}</em></div>`).join('');
}

function statsFullDate(k){ return new Intl.DateTimeFormat(loc(), { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }).format(parseIso(k)); }
function statsShortDate(k){ return new Intl.DateTimeFormat(loc(), { day: 'numeric', month: 'short' }).format(parseIso(k)); }
function statsTip(el){ return esc(el.dataset.tip || ''); }

function statsRenderDaily(st){
  const host = $('stDaily');
  if (!st.days.length || (!st.blocks && !st.focus)){
    host.innerHTML = `<p class="hint empty">${t('stNoData')}</p>`; return;
  }
  const visible = Object.keys(st.typeTotals).filter(id => !statsHidden.has(id));
  if (!visible.length && st.typeList.length) visible.push(...st.typeList.map(x => x[0]));
  const n = st.days.length, W = Math.max(560, n * 28 + 76), H = 244, L = 46, Rm = 14, T = 14, B = 44;
  const maxFocus = Math.max(...st.days.map(d => mins(d.focus)), 1);
  const maxM = Math.max(60, ...st.days.map(d => d.minutes), maxFocus);
  const x = i => L + i * (W - L - Rm) / n;
  const bw = Math.min(24, (W - L - Rm) / n * .62);
  const y = v => T + (H - T - B) * (1 - v / maxM);
  let svg = `<svg class="schart" viewBox="0 0 ${W} ${H}" width="${W}" height="${H}" role="img">`;
  for (let g = 0; g <= 4; g++) {
    const v = maxM * g / 4, yy = y(v);
    svg += `<line class="sgrid" x1="${L}" x2="${W - Rm}" y1="${yy}" y2="${yy}"/><text class="slbl" x="${L - 7}" y="${yy + 3}" text-anchor="end">${Math.round(v / 60)}${t('h')}</text>`;
  }
  const step = Math.max(1, Math.ceil(n / 9));
  st.days.forEach((d, i) => {
    let acc = 0;
    visible.forEach(id => {
      const m = d.types[id] || 0; if (!m) return;
      const yy = y(acc + m), hh = Math.max(1, y(acc) - yy), tp = tname(tmap[id] || { name: '?' });
      const tip = statsFullDate(d.date) + '\n' + tp + ': ' + hrs(m) + ' ' + t('h');
      svg += `<rect class="sbar" data-day="${d.date}" data-tip="${esc(tip)}" x="${x(i) + ((W - L - Rm) / n - bw) / 2}" y="${yy}" width="${bw}" height="${hh}" rx="2" fill="${tmap[id]?.color || '#888'}"/>`;
      acc += m;
    });
    if (i % step === 0 || n <= 12)
      svg += `<text class="slbl" x="${x(i) + (W - L - Rm) / n / 2}" y="${H - B + 18}" text-anchor="middle">${statsShortDate(d.date)}</text>`;
  });
  if (st.days.some(d => d.focus)) {
    const pts = st.days.map((d, i) => `${x(i) + (W - L - Rm) / n / 2},${y(mins(d.focus))}`).join(' ');
    svg += `<polyline class="sfocus" points="${pts}"/>`;
    st.days.forEach((d, i) => {
      svg += `<circle class="sfocus-dot" cx="${x(i) + (W - L - Rm) / n / 2}" cy="${y(mins(d.focus))}" r="2.5" data-day="${d.date}" data-tip="${esc(statsFullDate(d.date) + '\n' + t('stFocus') + ': ' + mins(d.focus) + ' ' + t('stMinutes'))}"/>`;
    });
  }
  svg += `<rect class="schart-hit" x="${L}" y="${T}" width="${W - L - Rm}" height="${H - T - B}" fill="transparent"/>`;
  svg += `</svg>`;
  const legend = st.typeList.map(([id, m]) => {
    const tp = tmap[id] || { name: '?', color: '#888' };
    return `<button type="button" class="lgbtn ${statsHidden.has(id) ? 'off' : ''}" data-ftype="${id}"><i style="background:${tp.color}"></i>${tname(tp)} <b>${hrs(m)} ${t('h')}</b></button>`;
  }).join('');
  host.innerHTML = `<div class="chart-wrap" dir="ltr">${svg}</div><div class="chart-legend">${legend}<span class="lgfocus"><i class="dash"></i>${t('stFocus')}</span></div><p class="hint">${t('stShowDay')}</p>`;
}

function statsRenderSubs(st){
  const host = $('stSubs'); if (!host) return;
  if (!st.subList?.length) { host.innerHTML = `<p class="hint empty">${t('noSubsData')}</p>`; return; }
  const max = Math.max(...st.subList.map(x => x.minutes), 1);
  host.innerHTML = st.subList.map(x => {
    const tp = tmap[x.sub.typeId] || { name: '?', color: '#888' };
    const label = `${tname(tp)} · ${esc(x.sub.name)}`, tip = `${label}\n${hrs(x.minutes)} ${t('h')} (${pct(x.minutes, st.total)}%)\n${x.blocks} ${t('stBlocksUnit')} · ${hrs(x.done)} ${t('h')} ${t('stDoneTime')}`;
    return `<div class="substat" data-tip="${esc(tip)}"><div class="substat-h"><i style="background:${tp.color}"></i><span>${label}</span><b>${hrs(x.minutes)} ${t('h')}</b><em>${pct(x.minutes, st.typeTotals[x.sub.typeId] || st.total)}%</em></div><div class="tbar"><u style="width:${Math.round(x.minutes / max * 100)}%;background:${tp.color}"></u></div></div>`;
  }).join('');
}

function statsRenderTypes(st){
  const host = $('stTypes');
  if (!st.typeList.length) { host.innerHTML = `<p class="hint empty">${t('stNoData')}</p>`; return; }
  const R = 58, C = 2 * Math.PI * R, cx = 86, cy = 86;
  let acc = 0, segs = '';
  st.typeList.forEach(([id, m]) => {
    const tp = tmap[id] || { name: '?', color: '#888' }, len = m / st.total * C, tip = tname(tp) + ': ' + hrs(m) + ' ' + t('h') + ' (' + pct(m, st.total) + '%)';
    segs += `<circle class="sseg ${statsHidden.has(id) ? 'off' : ''}" data-ftype="${id}" data-tip="${esc(tip)}" cx="${cx}" cy="${cy}" r="${R}" fill="none" stroke="${tp.color}" stroke-width="21" stroke-dasharray="${len} ${C - len}" stroke-dashoffset="${-acc}" transform="rotate(-90 ${cx} ${cy})"/>`;
    acc += len;
  });
  const legend = st.typeList.map(([id, m]) => {
    const tp = tmap[id] || { name: '?', color: '#888' };
    return `<button type="button" class="lgbtn ${statsHidden.has(id) ? 'off' : ''}" data-ftype="${id}"><i style="background:${tp.color}"></i>${tname(tp)} <b>${pct(m, st.total)}%</b></button>`;
  }).join('');
  host.innerHTML = `<div class="donut-wrap"><svg class="donut" viewBox="0 0 172 172" width="172" height="172" role="img">${segs}
    <text class="donut-t" x="${cx}" y="${cy - 5}" text-anchor="middle">${hrs(st.total)}${t('h')}</text>
    <text class="donut-s" x="${cx}" y="${cy + 14}" text-anchor="middle">${st.blocks} ${t('stBlocksUnit')}</text></svg>
    <div class="chart-legend col">${legend}</div></div>`;
}

function statsRenderWeekday(st){
  const host = $('stWeekday');
  if (!st.blocks) { host.innerHTML = `<p class="hint empty">${t('stNoData')}</p>`; return; }
  const order = [...Array(7)].map((_, i) => (S.weekStart + i) % 7);
  const sums = {}, done = {};
  st.days.forEach(d => { const w = parseIso(d.date).getDay(); sums[w] = (sums[w] || 0) + d.minutes; done[w] = (done[w] || 0) + d.done; });
  const max = Math.max(60, ...order.map(w => sums[w] || 0));
  const W = 360, H = 190, L = 10, B = 30, T = 10, col = (W - L - 10) / 7, bw = col * .3;
  const y = v => T + (H - T - B) * (1 - v / max);
  const wd = new Intl.DateTimeFormat(loc(), { weekday: 'short' });
  let svg = `<svg class="schart" viewBox="0 0 ${W} ${H}" width="${W}" height="${H}">`;
  for (let g = 0; g <= 3; g++) { const yy = y(max * g / 3); svg += `<line class="sgrid" x1="${L}" x2="${W - 10}" y1="${yy}" y2="${yy}"/>`; }
  order.forEach((w, i) => {
    const x0 = L + i * col + (col - bw * 2 - 4) / 2, planned = sums[w] || 0, dn = done[w] || 0;
    const label = wd.format(new Date(2024, 0, 7 + w));
    const tip = `${label}\n${t('stPlannedVsDone')}: ${hrs(planned)} / ${hrs(dn)} ${t('h')}`;
    svg += `<rect class="sbar" data-tip="${esc(tip)}" x="${x0}" y="${y(planned)}" width="${bw}" height="${Math.max(1, y(0) - y(planned))}" rx="2" fill="var(--accent)"/>`;
    svg += `<rect class="sbar" data-tip="${esc(tip)}" x="${x0 + bw + 4}" y="${y(dn)}" width="${bw}" height="${Math.max(1, y(0) - y(dn))}" rx="2" fill="#2fa56f"/>`;
    svg += `<text class="slbl" x="${x0 + bw + 2}" y="${H - B + 17}" text-anchor="middle">${label}</text>`;
  });
  svg += `</svg>`;
  host.innerHTML = `<div class="chart-wrap" dir="ltr">${svg}</div><div class="chart-legend"><span class="lgaccent"><i></i>${t('stTotalTime')}</span><span class="lgdone"><i></i>${t('stDoneTime')}</span></div>`;
}

function statsRenderHours(st){
  const host = $('stHours');
  if (!st.blocks) { host.innerHTML = `<p class="hint empty">${t('stNoData')}</p>`; return; }
  const minsByHour = [...Array(24)].fill(0);
  st.days.forEach(d => d.blockList.forEach(b => {
    for (let h = 0; h < 24; h++) minsByHour[h] += Math.max(0, Math.min(b.endMin, (h + 1) * 60) - Math.max(b.startMin, h * 60));
  }));
  const max = Math.max(60, ...minsByHour), peak = minsByHour.indexOf(max);
  const W = 430, H = 180, L = 8, B = 28, T = 8, col = (W - L - 8) / 24;
  const y = v => T + (H - T - B) * (1 - v / max);
  let svg = `<svg class="schart" viewBox="0 0 ${W} ${H}" width="${W}" height="${H}">`;
  for (let g = 0; g <= 3; g++) { const yy = y(max * g / 3); svg += `<line class="sgrid" x1="${L}" x2="${W - 8}" y1="${yy}" y2="${yy}"/>`; }
  minsByHour.forEach((m, h) => {
    const x0 = L + h * col + col * .16, tip = `${t('stHours')} ${pad(h)}:00\n${hrs(m)} ${t('h')}`;
    svg += `<rect class="sbar" data-tip="${esc(tip)}" x="${x0}" y="${y(m)}" width="${col * .68}" height="${Math.max(m ? 1 : 0, y(0) - y(m))}" rx="2" fill="var(--accent)" opacity="${m ? .9 : .18}"/>`;
    if (h % 3 === 0) svg += `<text class="slbl" x="${x0 + col * .34}" y="${H - B + 16}" text-anchor="middle">${pad(h)}</text>`;
  });
  svg += `</svg>`;
  host.innerHTML = `<div class="chart-wrap" dir="ltr">${svg}</div><p class="hint">${t('stPeak')}: ${pad(peak)}:00 · ${hrs(max)} ${t('h')}</p>`;
}

function statsRenderTable(st){
  const rows = st.typeList.map(([id, m]) => {
    const tp = tmap[id] || { name: '?', color: '#888' };
    return `<tr><td><span class="tdot" style="background:${tp.color}"></span>${tname(tp)}</td><td>${hrs(m)} ${t('h')}</td><td>${pct(m, st.total)}%</td>
      <td><div class="tbar"><u style="width:${pct(m, st.total)}%;background:${tp.color}"></u></div></td></tr>`;
  }).join('');
  $('stTable').innerHTML = `<h3>${t('stByType')}</h3>` + (rows ? `<div class="tbl-wrap"><table class="stat-table"><thead><tr><th>${t('stByType')}</th><th>${t('stTotalTime')}</th><th>% ${t('stOfTotal')}</th><th></th></tr></thead><tbody>${rows}</tbody></table></div>` : `<p class="hint empty">${t('stNoData')}</p>`);
}

function statsRenderDayDetail(st){
  const host = $('stDayDetail');
  if (!statsSelDay || !st.by[statsSelDay]) { host.innerHTML = ''; return; }
  const d = st.by[statsSelDay];
  const blocks = d.blockList.slice().sort((a, b) => a.startMin - b.startMin).map(b => {
    const tp = tmap[b.typeId] || { name: '?', color: '#888' };
    return `<div class="day-row"><i class="tdot" style="background:${tp.color}"></i><span class="grow">${tname(tp)}<small>${fmt(b.startMin)} – ${fmt(b.endMin)}</small></span><em class="pill ${b.status}">${t('st' + (b.status || 'Planned'))}</em></div>`;
  }).join('');
  const evs = d.eventList.slice().sort((a, b) => a.timeMin - b.timeMin).map(e =>
    `<div class="day-row"><i class="dot ${e.status}"></i><span class="grow">${esc(e.title || t('untitled'))}<small>${fmt(e.timeMin)} – ${fmt(e.timeMin + e.durationMin)}</small></span><em class="pill ${e.status}">${t({ Confirmed: 'ok', Missed: 'missed', Skipped: 'skipped' }[e.status] || 'pend')}</em></div>`).join('');
  host.innerHTML = `<section class="card day-detail"><div class="day-detail-h"><h3>${t('stDayDetail')} · ${statsFullDate(d.date)}</h3><button type="button" data-close-day>${ic('x')}</button></div>
    <div class="day-detail-sums"><span>${t('stTotalTime')}: <b>${hrs(d.minutes)} ${t('h')}</b></span><span>${t('stDoneTime')}: <b>${hrs(d.done)} ${t('h')}</b></span><span>${t('stFocus')}: <b>${mins(d.focus)} ${t('stMinutes')}</b></span><span>${t('stAppts')}: <b>${d.eventList.length}</b></span></div>
    ${blocks ? `<h4>${t('stBlockCount')}</h4>${blocks}` : ''}${evs ? `<h4>${t('stAppts')}</h4>${evs}` : ''}${!blocks && !evs ? `<p class="hint empty">${t('stNoData')}</p>` : ''}</section>`;
}

// ---- interactions ----
$('statsPresets').addEventListener('click', e => {
  const b = e.target.closest('button'); if (!b) return;
  statsSetRange(b.dataset.mode); drawStatsPage(); loadStats();
});
$('stApply').addEventListener('click', () => {
  const s = $('stStart').value, e = $('stEnd').value;
  if (!s || !e || s > e) return toast('timeBad');
  let end = e;
  if ((parseIso(e) - parseIso(s)) / 86400000 > 366) end = iso(addDays(parseIso(s), 366));
  statsMode = 'custom'; statsStart = s; statsEnd = end; statsSelDay = null; statsSyncControls(); drawStatsPage(); loadStats();
});
$('statsView').addEventListener('click', e => {
  const bar = e.target.closest('[data-day]');
  if (bar) { statsSelDay = bar.dataset.day; drawStatsPage(); return; }
  if (e.target.closest('[data-close-day]')) { statsSelDay = null; drawStatsPage(); return; }
  const lg = e.target.closest('[data-ftype]');
  if (lg) {
    const id = lg.dataset.ftype;
    if (statsHidden.has(id)) statsHidden.delete(id);
    else if (statsHidden.size < Math.max(1, statsRaw?.types?.length || 1) - 1) statsHidden.add(id);
    drawStatsPage();
  }
});

// Tooltips for stats + month/year cells (delegated, works for all rendered surfaces).
(() => {
  const tip = $('chartTip');
  let ticking = false;
  document.addEventListener('pointermove', e => {
    if (ticking) return; ticking = true;
    requestAnimationFrame(() => {
      ticking = false;
      const el = e.target.closest && e.target.closest('[data-tip]');
      const text = el && (el.dataset.tip || '');
      if (document.querySelector('.block.drag')) { tip.classList.remove('on'); return; }
      if (!text || e.target.closest('dialog')) { tip.classList.remove('on'); return; }
      tip.textContent = text; tip.classList.add('on');
      const w = tip.offsetWidth, h = tip.offsetHeight;
      let x = e.clientX + 14, y = e.clientY + 14;
      if (x + w > innerWidth - 8) x = e.clientX - w - 14;
      if (y + h > innerHeight - 8) y = e.clientY - h - 14;
      tip.style.left = Math.max(8, x) + 'px'; tip.style.top = Math.max(8, y) + 'px';
    });
  }, { passive: true });
  document.addEventListener('pointerdown', () => tip.classList.remove('on'), true);
  document.addEventListener('scroll', () => tip.classList.remove('on'), true);
  window.addEventListener('blur', () => tip.classList.remove('on'));
})();
