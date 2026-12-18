// ---- Timers & reminders tabs ----
let TM = { timers: [], logs: [], reminders: [] };
const L2 = (a, e) => S.lang === 'ar' ? a : e;
const active = () => TM.timers.find(x => x.status === 'Running' || x.status === 'Paused');
const leftSec = x => x.status === 'Running' ? Math.max(0, Math.ceil((x.endsAt - Date.now()) / 1000)) : x.remainingSec;
const dur = s => `${pad(Math.floor(s / 3600))}:${pad(Math.floor(s / 60) % 60)}:${pad(s % 60)}`;
const when = ms => new Date(ms).toLocaleString(loc(), { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit', hour12: S.timeFmt !== '24' });
async function loadTime(){ TM = await call('getTime'); drawTime(); }
async function act(action, data){ await call(action, data); loadTime(); }
const btn = (a, id, icon, text, cls = '', title = '') => `<button class="${cls}" data-a="${a}" data-id="${id}"${title ? ` title="${esc(title)}"` : ''}>${ic(icon)}${text}</button>`;
const editTimerBtn = x => btn('timerEdit', x.id, 'pencil', '', '', L2('تعديل التايمر', 'Edit timer'));
const editReminderBtn = x => btn('reminderEdit', x.id, 'pencil', '', '', L2('تعديل التذكير', 'Edit reminder'));

function drawTime(){
  const a = active();
  $('tmChip').style.display = a ? '' : 'none';
  document.querySelectorAll('[data-ar]').forEach(el => el[el.tagName === 'INPUT' ? 'placeholder' : 'textContent'] = L2(el.dataset.ar, el.dataset.en));
  $('tmActive').innerHTML = `<div class="ring" style="--p:${a ? leftSec(a) / a.durationSec * 100 : 0}"><div><b class="clk" dir="ltr">${dur(a ? leftSec(a) : 0)}</b><small>${a ? esc(a.title) : L2('مفيش تايمر شغال', 'No timer running')}</small></div></div>`
    + (a ? `<div class="seg">${a.status === 'Running' ? btn('timerPause', a.id, 'pause', L2('إيقاف مؤقت', 'Pause')) : btn('timerResume', a.id, 'play', L2('كمّل', 'Resume'), 'pri')}${btn('timerStop', a.id, 'square', L2('إنهاء', 'Stop'))}${editTimerBtn(a)}${btn('timerDelete', a.id, 'trash-2', '', 'danger', L2('مسح التايمر', 'Delete timer'))}</div>` : '');
  const today = iso(new Date()), week = iso(weekStart(new Date()));
  const focus = from => Math.round(TM.timers.filter(x => iso(new Date(x.createdAt)) >= from).reduce((n, x) => n + x.durationSec - leftSec(x), 0) / 60);
  const stat = (l, v) => `<div class="sc"><span>${l}</span><b>${v}</b></div>`;
  $('tmStats').innerHTML = stat(L2('تركيز النهاردة', 'Focus today'), `${focus(today)} ${t('min')}`) + stat(L2('تركيز الأسبوع', 'This week'), `${focus(week)} ${t('min')}`) + stat(L2('تايمرز كملت', 'Completed'), TM.timers.filter(x => x.status === 'Done').length);
  const names = { Start: L2('بدأ', 'Started'), Pause: L2('وقف مؤقت', 'Paused'), Resume: L2('كمّل', 'Resumed'), Stop: L2('اتقفل', 'Stopped'), Done: L2('خلص', 'Done'), Edit: L2('تعديل', 'Edited') };
  const state = { Running: names.Start, Paused: names.Pause, Stopped: names.Stop, Done: names.Done };
  const opened = new Set([...document.querySelectorAll('#tmList details[open]')].map(d => d.dataset.id));
  $('tmList').innerHTML = TM.timers.map(x => `<details class="item" data-id="${x.id}" ${opened.has(String(x.id)) ? 'open' : ''}><summary>${ic('timer')}<span class="grow">${esc(x.title || L2('تايمر', 'Timer'))}<small>${when(x.createdAt)} · ${Math.round(x.durationSec / 60)} ${t('min')}</small></span><em class="pill ${x.status}">${state[x.status]}</em>${editTimerBtn(x)}${btn('timerDelete', x.id, 'trash-2', '', 'danger', L2('مسح التايمر', 'Delete timer'))}</summary>${TM.logs.filter(l => l.timerId === x.id).map(l => `<div class="hint">${names[l.action]} · ${when(l.at)} · ${L2('فاضل', 'left')} ${dur(l.remainingSec)}</div>`).join('')}</details>`).join('') || `<p class="hint">${L2('ابدأ أول تايمر وهيظهر هنا', 'Start a timer and it shows up here')}</p>`;
  const row = r => `<div class="item">${ic(r.kind === 'Fast' ? 'timer' : 'bell')}<span class="grow">${esc(r.title || L2('تذكير', 'Reminder'))}<small>${when(r.dueAt)}</small></span>${r.status === 'Pending' ? btn('reminderDone', r.id, 'check', L2('خلصت', 'Done'), 'ok') : `<em class="pill Done">${names.Done}</em>`}${editReminderBtn(r)}${btn('reminderDelete', r.id, 'trash-2', '', 'danger', L2('مسح التذكير', 'Delete reminder'))}</div>`;
  const list = (title, rows) => rows.length ? `<h3>${title}</h3>${rows.map(row).join('')}` : '';
  $('rmList').innerHTML = list(L2('الجاية', 'Upcoming'), TM.reminders.filter(r => r.status === 'Pending')) + list(L2('اللي فاتت', 'Past'), TM.reminders.filter(r => r.status === 'Done').reverse())
    || `<p class="hint">${L2('مفيش تذكيرات لسه', 'No reminders yet')}</p>`;
}
setInterval(() => {
  const a = active(); if (!a) return;
  document.querySelectorAll('.clk, #tmChip').forEach(el => el.textContent = dur(leftSec(a)));
  const r = document.querySelector('.ring'); if (r) r.style.setProperty('--p', leftSec(a) / a.durationSec * 100);
}, 250);
for (const id of ['timersView', 'remView']) $(id).addEventListener('click', async e => {
  const b = e.target.closest('[data-a]'); if (!b) return;
  const a = b.dataset.a, nid = +b.dataset.id;
  if (a === 'timerEdit') { e.preventDefault(); return openTimerEdit(nid); }
  if (a === 'reminderEdit') { e.preventDefault(); return openReminderEdit(nid); }
  if (a === 'timerDelete') { e.preventDefault(); if (!await ask(L2('تمسح التايمر ده؟', 'Delete this timer?'))) return; }
  else if (a === 'reminderDelete' || a === 'reminderCancel') { if (!await ask(L2('تمسح التذكير ده؟', 'Delete this reminder?'))) return; }
  act(a, { id: nid });
});
$('tmPresets').addEventListener('click', e => { const b = e.target.closest('button'); if (b) $('tmMin').value = b.textContent; });
$('tmStart').onclick = () => { const minutes = Math.floor(+$('tmMin').value); if (minutes > 0 && minutes <= 1440) { act('timerStart', { title: $('tmTitle').value.trim(), minutes }); $('tmTitle').value = ''; } };
let fast = false;
$('rmKind').addEventListener('click', e => { const b = e.target.closest('button'); if (!b) return; fast = b.dataset.kind === 'fast';
  $('rmKind').querySelectorAll('button').forEach(x => x.classList.toggle('on', x === b)); $('rmDateBox').style.display = fast ? 'none' : ''; $('rmFastBox').style.display = fast ? '' : 'none'; });
$('rmPresets').addEventListener('click', e => { const b = e.target.closest('button'); if (b) $('rmMin').value = b.textContent; });
const soon = new Date(Date.now() + 30 * 60000);
$('rmDay').value = $('rmDay').min = iso(soon); $('rmTime').value = `${pad(soon.getHours())}:${pad(soon.getMinutes())}`;
$('rmAdd').onclick = () => {
  const m = Math.floor(+$('rmMin').value), dueAt = fast ? Date.now() + m * 60000 : new Date(`${$('rmDay').value}T${$('rmTime').value}`).getTime();
  if (!(dueAt > Date.now()) || (fast && m > 1440)) return $(fast ? 'rmMin' : 'rmDay').focus();
  act('reminderAdd', { title: $('rmTitle').value.trim(), dueAt, fast }); $('rmTitle').value = '';
};
$('tmChip').onclick = () => { view = 'timers'; load(); };

// ---- Edit timer / reminder ----
let tmEdId = 0, rmEdId = 0, rmEdOrig = { day: '', time: '', dueAt: 0 };
function openTimerEdit(id){
  const t = TM.timers.find(x => x.id === id); if (!t) return;
  tmEdId = id;
  $('tmEdTitle').value = t.title || '';
  $('tmEdMin').value = Math.max(1, Math.round(t.durationSec / 60));
  $('tmEditDlg').showModal(); $('tmEdTitle').focus(); $('tmEdTitle').select();
}
$('tmEdCancel').onclick = () => $('tmEditDlg').close();
$('tmEdSave').onclick = async () => {
  const minutes = Math.floor(+$('tmEdMin').value);
  if (!(minutes > 0 && minutes <= 1440)) { $('tmEdMin').focus(); return; }
  const ok = await call('timerUpdate', { id: tmEdId, title: $('tmEdTitle').value.trim(), minutes });
  if (!ok) { $('tmEdMin').focus(); return; }
  $('tmEditDlg').close(); loadTime();
};
function openReminderEdit(id){
  const r = TM.reminders.find(x => x.id === id); if (!r) return;
  rmEdId = id;
  const d = new Date(r.dueAt), day = iso(d), time = `${pad(d.getHours())}:${pad(d.getMinutes())}`;
  rmEdOrig = { day, time, dueAt: r.dueAt };
  $('rmEdTitle').value = r.title || ''; $('rmEdDay').value = day; $('rmEdTime').value = time;
  $('rmEditDlg').showModal(); $('rmEdTitle').focus(); $('rmEdTitle').select();
}
$('rmEdCancel').onclick = () => $('rmEditDlg').close();
$('rmEdSave').onclick = async () => {
  const r = TM.reminders.find(x => x.id === rmEdId); if (!r) return;
  const day = $('rmEdDay').value, time = $('rmEdTime').value;
  if (!day || !time) return;
  const dueAt = day === rmEdOrig.day && time === rmEdOrig.time ? rmEdOrig.dueAt : new Date(`${day}T${time}`).getTime();
  if (r.status === 'Pending' && dueAt <= Date.now()) return toast('timeFuture');
  const ok = await call('reminderUpdate', { id: rmEdId, title: $('rmEdTitle').value.trim(), dueAt });
  if (!ok) return toast('timeFuture');
  $('rmEditDlg').close(); loadTime();
};
if (wv) init().then(loadTime);
