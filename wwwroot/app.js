// ---- Bridge to C# ----
const pending = new Map(); let nextId = 1;
const wv = window.chrome && window.chrome.webview;
if (wv) wv.addEventListener('message', e => {
  if (e.data.push === 'time') { loadTime(); if (view === 'stats') loadStats(); else if (!isPage()) load(); return; }
  if (e.data.push === 'notes') { if (view === 'notes') loadNotes(); return; }
  if (e.data.push) { if (!drag) load(); return; }
  const r = pending.get(e.data.id); if (r) { pending.delete(e.data.id); r(e.data.result); }
});
const call = (action, data = {}) => new Promise(res => { const id = nextId++; pending.set(id, res); wv.postMessage({ id, action, data }); });

// ---- Settings & i18n ----
const DEF = { theme:'dark', lang:'ar', timeFmt:'12', weekStart:6, blockLen:120, startup:false, quitOnClose:false, popupOn:true, accent:'auto', rowH:84, alertsOn:true, leadMin:15, repeat:0, sound:true, balloon:true, sbSize:10, radius:10, showStats:true, zoom:64,
  islandPos:'center', islandShape:'round', islandWidth:440, islandHandle:true, islandHandleSize:64, islandNotes:true, islandDelay:2, islandShowAfter:1, islandNow:true, islandNext:true, islandTimer:true, islandReminders:true, islandActions:true,
  islands:[{ id:'default', name:'', pos:'center', shape:'round', width:440, handle:true, handleSize:64, delay:2, showAfter:1, now:true, next:true, notes:true, timer:true, reminders:true, btnTimer:true, btnReminder:true, btnFast:true, btnNote:true }] };
let S = { ...DEF };
const I18N = {
  ar: { today:'النهاردة', prev:'السابق', next:'التالي', h:'س', min:'دقيقة', vw:'أسبوع', vm:'شهر', vy:'سنة', vt:'التايمر', vr:'التذكيرات', vn:'ملاحظات', vs:'الإحصائيات', popupOn:'القايمة العلوية',
    settings:'الإعدادات', close:'تم', theme:'المظهر', dark:'داكن', light:'فاتح', lang:'اللغة', timeFmt:'نظام الوقت', h12:'12 ساعة', h24:'24 ساعة',
    weekStart:'بداية الأسبوع', d6:'السبت', d0:'الأحد', d1:'الاثنين', blockLen:'مدة البلوك الافتراضية', startup:'التشغيل مع الويندوز', quitOnClose:'إنهاء البرنامج عند الإغلاق', on:'شغّال', off:'مقفول',
    accent:'لون التمييز', auto:'تلقائي', tpIcon:'الأيقونة', rowH:'ارتفاع الأيام', sbSize:'سُمك شريط التمرير', radius:'استدارة الحواف', sizeS:'صغير', sizeM:'وسط', sizeL:'كبير', showStats:'عرض الإحصائيات',
    am:'ص', pm:'م', del:'حذف', addEv:'إضافة معاد', clash:'فيه بلوك تاني في المكان ده', clash2:'البلوك بيتداخل مع بلوك تاني',
    evNew:'معاد جديد', evEdit:'تعديل المعاد', evTitle:'العنوان', evTime:'الوقت', evDur:'المدة', save:'حفظ', cancel:'إلغاء', evOut:'المعاد لازم يفضل جوه البلوك', evClash:'فيه معاد تاني في الوقت ده',
    newType:'نوع جديد', tpNew:'نوع بلوك جديد', tpEdit:'تعديل النوع', tpName:'الاسم', tpColor:'اللون', typeUsed:'النوع ده مستخدم في بلوكس، احذفها الأول', editType:'تعديل',
    stW:'وقت الأسبوع', stM:'وقت الشهر', stY:'وقت السنة', appts:'المواعيد', ok:'حضرت', missed:'فاتك', skipped:'فاتني', pend:'مستني', total:'الإجمالي' },
  en: { today:'Today', prev:'Previous', next:'Next', h:'h', min:'min', vw:'Week', vm:'Month', vy:'Year', vt:'Timer', vr:'Reminders', vn:'Notes', vs:'Statistics', popupOn:'Top popup',
    settings:'Settings', close:'Done', theme:'Theme', dark:'Dark', light:'Light', lang:'Language', timeFmt:'Time format', h12:'12-hour', h24:'24-hour',
    weekStart:'Week starts on', d6:'Saturday', d0:'Sunday', d1:'Monday', blockLen:'Default block length', startup:'Start with Windows', quitOnClose:'Quit completely on close', on:'On', off:'Off',
    accent:'Primary color', auto:'Auto', tpIcon:'Block icon', rowH:'Day row height', sbSize:'Scrollbar thickness', radius:'Corner roundness', sizeS:'Small', sizeM:'Medium', sizeL:'Large', showStats:'Show statistics',
    am:'AM', pm:'PM', del:'Delete', addEv:'Add appointment', clash:'Another block is already there', clash2:'The block overlaps another block',
    evNew:'New appointment', evEdit:'Edit appointment', evTitle:'Title', evTime:'Time', evDur:'Duration', save:'Save', cancel:'Cancel', evOut:'The appointment must stay inside the block', evClash:'Another appointment is at that time',
    newType:'New type', tpNew:'New block type', tpEdit:'Edit type', tpName:'Name', tpColor:'Color', typeUsed:'This type is used by blocks. Delete them first', editType:'Edit',
    stW:'This week', stM:'This month', stY:'This year', appts:'Appointments', ok:'attended', missed:'missed', skipped:'skipped', pend:'pending', total:'Total' }
};
Object.assign(I18N.ar, { islandWord:'جزيرة', islandNamePh:'اسم الجزيرة (اختياري)', islandSections:'الأقسام', islandButtons:'الأزرار', btnTimerL:'زر التايمر', btnReminderL:'زر التذكير', btnFastL:'زر السريع', btnNoteL:'زر الملاحظة', islandNew:'جزيرة جديدة' });
Object.assign(I18N.en, { islandWord:'Island', islandNamePh:'Island name (optional)', islandSections:'Sections', islandButtons:'Buttons', btnTimerL:'Timer button', btnReminderL:'Reminder button', btnFastL:'Fast button', btnNoteL:'Note button', islandNew:'New island' });
const EN_TYPES = { 'دراسة':'Study', 'شغل':'Work', 'رياضة':'Exercise', 'راحة':'Rest' };
Object.assign(I18N.ar, { alertsOn:'التنبيهات', leadMin:'التنبيه قبل المعاد بـ', repeat:'تكرار تنبيه الفوات', sound:'الصوت', balloon:'إشعار ويندوز كمان', testAlert:'جرّب التنبيه', testY:'الأصفر', testR:'الأحمر',
  blkEdit:'تفاصيل البلوك', blkType:'النوع', blkSub:'تصنيف فرعي', subNone:'بدون تصنيف فرعي', tpSubs:'تصنيفات فرعية', addSub:'ضيف', subNamePh:'اسم التصنيف الفرعي…', subSaveFirst:'احفظ النوع الأول وبعدين ضيف التصنيفات الفرعية.', subUsed:'التصنيف الفرعي ده مستخدم في بلوكس، انقلها الأول', blkStatus:'الحالة', blkStart:'من', blkEnd:'إلى', blkNotes:'ملاحظات', stPlanned:'مخطط', stDoing:'شغّال', stDone:'خلص', stCancelled:'اتلغى',
  undone:'تم التراجع', redone:'تمت الإعادة', timeBad:'النهاية لازم تكون بعد البداية', busy:'مشغول', untitled:'موعد', sBlocks:'البلوكس', sDone:'خلصت', sUpcoming:'الجاي', sNext:'الأقرب', blkWord:'بلوك', apptWord:'موعد', noteIcon:'فيه ملاحظات' });
Object.assign(I18N.en, { alertsOn:'Alerts', leadMin:'Warn before appointment', repeat:'Repeat missed alert', sound:'Sound', balloon:'Also Windows notification', testAlert:'Test alert', testY:'Yellow', testR:'Red',
  blkEdit:'Block details', blkType:'Type', blkSub:'Subcategory', subNone:'None', tpSubs:'Subcategories', addSub:'Add', subNamePh:'Subcategory name…', subSaveFirst:'Save the type first, then add subcategories.', subUsed:'This subcategory is used by blocks. Move them first', blkStatus:'Status', blkStart:'From', blkEnd:'To', blkNotes:'Notes', stPlanned:'Planned', stDoing:'In progress', stDone:'Done', stCancelled:'Cancelled',
  undone:'Undone', redone:'Redone', timeBad:'End must be after start', busy:'Busy', untitled:'Appointment', sBlocks:'Blocks', sDone:'done', sUpcoming:'Upcoming', sNext:'Next', blkWord:'blocks', apptWord:'appts', noteIcon:'Has notes' });
Object.assign(I18N.ar, { previewIsland:'جرّب الجزيرة الآن', cont:'كمّل', sq:'حادة', sizeXL:'كبير جدًا', cData:'البيانات', cIsland:'الجزيرة العلوية', cAlerts:'التنبيهات',
  islandPos:'مكان الظهور', pCenter:'الوسط', pLeft:'الشمال', pRight:'اليمين', islandShape:'الشكل', shRound:'حسب الاستدارة', shPill:'كبسولة', shNotch:'ملتصقة بالحافة',
  islandWidth:'العرض', wS:'صغير', wM:'وسط', wL:'كبير', islandDelay:'تختفي بعد', islandShowAfter:'تظهر بعد', islandNow:'عرض «دلوقتي»', islandNext:'عرض «الجاي»', islandTimer:'عرض التايمر الشغال', islandReminders:'عرض التذكيرات', islandActions:'أزرار تايمر / تذكير', remWord:'تذكير',
  islandHint:'بتظهر لما تحط الماوس على المقبض الصغير في حافة الشاشة العلوية (أو على الحافة نفسها) وتستقر عليه للمدة اللي تحددها في «تظهر بعد». اسحب لفوق عليها (أو استخدم زر الملاحظة) عشان تكتب ملاحظة سريعة. المقبض تقدر تخفيه أو تغيّر حجمه من هنا.', sec:'ث',
  islandHandle:'مقبض الظهور', islandHandleSize:'حجم المقبض', islandNotes:'ملاحظات الجزيرة', space:'الفضاء',
  dataTitle:'نسخ احتياطي', dataText:'بياناتك محفوظة على الجهاز بس. لو الجهاز اتفرمت أو البرنامج اتمسح هتروح، فخد نسخة احتياطية من وقت للتاني.',
  exportBtn:'تصدير البيانات', importBtn:'استيراد بيانات', openFolder:'فتح مجلد البيانات',
  importAsk:'الاستيراد هيستبدل كل البيانات الحالية (هتتحفظ نسخة تلقائية قبله). تكمل؟', exported:'تم التصدير', imported:'تم الاستيراد', importBad:'الملف ده مش نسخة صالحة', noNotes:'مفيش ملاحظات', blkDate:'التاريخ', blkLen:'المدة', blkAppts:'المواعيد جوه البلوك', edit:'تعديل' });
Object.assign(I18N.en, { previewIsland:'Preview island', cont:'Continue', sq:'Sharp', sizeXL:'Extra large', cData:'Data', cIsland:'Top island', cAlerts:'Alerts',
  islandPos:'Appears at', pCenter:'Center', pLeft:'Left', pRight:'Right', islandShape:'Shape', shRound:'Follow roundness', shPill:'Pill', shNotch:'Attached to edge',
  islandWidth:'Width', wS:'Small', wM:'Medium', wL:'Large', islandDelay:'Hides after', islandShowAfter:'Appears after', islandNow:'Show “Now”', islandNext:'Show “Next”', islandTimer:'Show running timer', islandReminders:'Show reminders', islandActions:'Timer / reminder buttons', remWord:'Reminder',
  islandHint:'It drops down when the mouse rests on the small handle at the top edge (or anywhere on the top edge) for the “Appears after” time. Swipe up on it (or use the Note button) for a quick note. You can hide or resize the handle here.', sec:'s',
  islandHandle:'Hover handle', islandHandleSize:'Handle size', islandNotes:'Island notes', space:'Space',
  dataTitle:'Backup', dataText:'Your data lives on this device only. If the PC is reset or the app is deleted it is gone, so export a backup from time to time.',
  exportBtn:'Export data', importBtn:'Import data', openFolder:'Open data folder',
  importAsk:'Import will replace all current data (an automatic backup is saved first). Continue?', exported:'Exported', imported:'Imported', importBad:'This file is not a valid backup', noNotes:'No notes', blkDate:'Date', blkLen:'Length', blkAppts:'Appointments in this block', edit:'Edit' });
Object.assign(I18N.ar, {
  statsWeekly:'أسبوعي', statsMonthly:'شهري', statsCustom:'مخصص', statsFrom:'من', statsTo:'إلى', statsApply:'تطبيق',
  stDaily:'النشاط اليومي', stByType:'التوزيع حسب النوع', stBySub:'التوزيع حسب التصنيف الفرعي', noSubsData:'مفيش بلوكس بتصنيفات فرعية في الفترة دي', stWeekday:'حسب أيام الأسبوع', stHours:'حسب ساعات اليوم',
  stTotalTime:'إجمالي الوقت المخطط', stDoneTime:'وقت مكتمل', stBlockCount:'عدد البلوكس', stDoneCount:'مكتملة', stFocus:'وقت التركيز',
  stAppts:'المواعيد', stAttended:'حضرت', stMissed:'فاتت', stSkipped:'فاتتني', stPending:'مستنية', stCompletion:'نسبة الإنجاز',
  stAvgDay:'متوسط اليوم', stBusiest:'أكثر يوم انشغالًا', stStreak:'أيام متتابعة', stNoData:'مفيش بيانات في الفترة دي', stDayDetail:'تفاصيل اليوم',
  stMinutes:'دقيقة', stHoursUnit:'ساعة', stBlocksUnit:'بلوك', stShowDay:'اضغط على العمود لعرض تفاصيل اليوم', stPeak:'أكثر ساعة',
  stRangeWeek:'الأسبوع الحالي', stRangeMonth:'الشهر الحالي', stRangeCustom:'فترة مخصصة', stPlannedVsDone:'مخطط / مكتمل', stOfTotal:'من الإجمالي',
  noteNew:'ملاحظة جديدة', noteTitlePh:'عنوان الملاحظة', noteBodyPh:'اكتب ملاحظتك هنا…', noteSearchPh:'ابحث في الملاحظات…', noteSaved:'تم حفظ الملاحظة',
  noteEdit:'تعديل الملاحظة', noteBody:'الملاحظة', noteEmpty:'اكتب حاجة الأول', noteNoResults:'مفيش ملاحظات مطابقة', noteCount:'ملاحظات',
  untitledNote:'ملاحظة بدون عنوان', notePin:'تثبيت', noteUnpin:'إلغاء التثبيت', noteIsland:'إظهار في الجزيرة العلوية', islandFull:'الجزيرة العلوية تستوعب ٣ ملاحظات كحد أقصى', noteDeleteAsk:'تمسح الملاحظة دي؟', pinned:'مثبتة', updated:'آخر تعديل',
  alarmTest:'جرّب المنبه', timerAlarm:'منبه التايمر', reminderAlarm:'منبه التذكير', alarmHint:'التايمر والتذكيرات بتفتح منبه كامل بصوت متكرر وإطار بينور.'
});
Object.assign(I18N.en, {
  statsWeekly:'Weekly', statsMonthly:'Monthly', statsCustom:'Custom', statsFrom:'From', statsTo:'To', statsApply:'Apply',
  stDaily:'Daily activity', stByType:'Breakdown by type', stBySub:'Breakdown by subcategory', noSubsData:'No blocks with subcategories in this period', stWeekday:'By weekday', stHours:'By hour of day',
  stTotalTime:'Planned time', stDoneTime:'Done time', stBlockCount:'Blocks', stDoneCount:'Completed', stFocus:'Focus time',
  stAppts:'Appointments', stAttended:'Attended', stMissed:'Missed', stSkipped:'Skipped', stPending:'Pending', stCompletion:'Completion rate',
  stAvgDay:'Daily average', stBusiest:'Busiest day', stStreak:'Active streak', stNoData:'No data in this period', stDayDetail:'Day details',
  stMinutes:'min', stHoursUnit:'hours', stBlocksUnit:'blocks', stShowDay:'Click a bar to see that day', stPeak:'Peak hour',
  stRangeWeek:'This week', stRangeMonth:'This month', stRangeCustom:'Custom range', stPlannedVsDone:'Planned / done', stOfTotal:'of total',
  noteNew:'New note', noteTitlePh:'Note title', noteBodyPh:'Write your note here…', noteSearchPh:'Search notes…', noteSaved:'Note saved',
  noteEdit:'Edit note', noteBody:'Note', noteEmpty:'Write something first', noteNoResults:'No matching notes', noteCount:'notes',
  untitledNote:'Untitled note', notePin:'Pin', noteUnpin:'Unpin', noteIsland:'Show in top island', islandFull:'The top island holds up to 3 notes', noteDeleteAsk:'Delete this note?', pinned:'Pinned', updated:'Updated',
  alarmTest:'Test alarm', timerAlarm:'Timer alarm', reminderAlarm:'Reminder alarm', alarmHint:'Timers and reminders open a full alarm with a looping sound and a flashing frame.'
});
const T = () => I18N[S.lang], t = k => T()[k] ?? k;
const hexRgb = h => { const v = h.replace('#',''); return `${parseInt(v.slice(0,2),16)}, ${parseInt(v.slice(2,4),16)}, ${parseInt(v.slice(4,6),16)}`; };
const esc = s => String(s).replace(/[&<>"']/g, c => `&#${c.charCodeAt(0)};`);
const tname = tp => esc((S.lang === 'en' && EN_TYPES[tp.name]) || tp.name);
// Subcategories of a type, and a block's subcategory name ('' when none).
const subsOf = typeId => subs.filter(s => s.typeId === typeId);
const subNameOf = b => { const s = b?.subId ? subs.find(x => x.id === b.subId) : null; return s && s.typeId === b.typeId ? esc(s.name) : ''; };
const blkLabel = b => { const sn = subNameOf(b); return tname(tmap[b.typeId] || { name: '?' }) + (sn ? ' · ' + sn : ''); };
// Dynamic Islands: a list of independent profiles. Older saved settings (flat island*
// keys, no list) migrate to a single profile built from those keys.
function islandProfileFromLegacy(s){
  const act = s.islandActions !== false;
  return { id:'default', name:'', pos:s.islandPos || 'center', shape:s.islandShape || 'round', width:s.islandWidth || 440,
    handle:s.islandHandle !== false, handleSize:s.islandHandleSize || 64, delay:s.islandDelay || 2,
    showAfter:s.islandShowAfter ?? 1,
    now:s.islandNow !== false, next:s.islandNext !== false, notes:s.islandNotes !== false, timer:s.islandTimer !== false, reminders:s.islandReminders !== false,
    btnTimer:act, btnReminder:act, btnFast:act, btnNote:act };
}
function normalizeIslands(){
  if (!Array.isArray(S.islands) || !S.islands.length) S.islands = [islandProfileFromLegacy(S)];
  S.islands.forEach((p, i) => {
    p.id ||= 'i' + i; p.name ||= ''; p.pos ||= 'center'; p.shape ||= 'round'; p.width ||= 440; p.handleSize ||= 64; p.delay ||= 2;
    if (p.showAfter === undefined || p.showAfter === null || isNaN(+p.showAfter)) p.showAfter = 1;
    p.showAfter = clamp(+p.showAfter, 0, 10);
    for (const k of ['handle', 'now', 'next', 'notes', 'timer', 'reminders', 'btnTimer', 'btnReminder', 'btnFast', 'btnNote']) if (p[k] === undefined) p[k] = true;
  });
}
function newIslandProfile(){
  const pos = ['left', 'right', 'center'][S.islands.length % 3];
  return { id:'i' + Date.now().toString(36), name:'', pos, shape:'round', width:440, handle:true, handleSize:64, delay:2, showAfter:1,
    now:true, next:true, notes:true, timer:true, reminders:true, btnTimer:true, btnReminder:true, btnFast:true, btnNote:true };
}
const isTime = () => view === 'timers' || view === 'reminders';
const isPage = () => isTime() || view === 'stats' || view === 'notes';
function ask(msg, yes = 'del'){ const d = $('cfDlg'); $('cfMsg').textContent = msg; $('cfYes').textContent = t(yes); $('cfYes').className = yes === 'del' ? 'danger' : 'pri'; d.returnValue = ''; d.showModal(); return new Promise(res => d.addEventListener('close', () => res(d.returnValue === 'y'), { once: true })); }
const askDel = () => ask(S.lang === 'ar' ? 'متأكد إنك عايز تمسح؟' : 'Delete this item?');
const SZ = [['sizeS'], ['sizeM'], ['sizeL']];
const SET = [
  ['theme', [['dark','dark'],['light','light'],['space','space']]], ['lang', [['ar','العربية'],['en','English']]],
  ['accent', [['auto','auto'],['#5B8DEF',''],['#30A46C',''],['#8E4EC6',''],['#E5548A',''],['#F59E0B',''],['#14B8A6','']]],
  ['timeFmt', [['12','h12'],['24','h24']]], ['weekStart', [[6,'d6'],[0,'d0'],[1,'d1']]],
  ['blockLen', [[60,''],[90,''],[120,''],[180,'']]],
  ['rowH', [[64,'sizeS'],[84,'sizeM'],[108,'sizeL']]], ['radius', [[0,'sq'],[4,'sizeS'],[10,'sizeM'],[16,'sizeL'],[24,'sizeXL']]], ['sbSize', [[6,'sizeS'],[10,'sizeM'],[14,'sizeL']]],
  ['showStats', [[true,'on'],[false,'off']]], ['startup', [[true,'on'],[false,'off']]], ['quitOnClose', [[true,'on'],[false,'off']]], ['popupOn', [[true,'on'],[false,'off']]],
  ['islandPos', [['left','pLeft'],['center','pCenter'],['right','pRight']]], ['islandShape', [['round','shRound'],['pill','shPill'],['notch','shNotch']]], ['islandWidth', [[380,'wS'],[440,'wM'],[520,'wL']]],
  ['islandHandle', [[true,'on'],[false,'off']]], ['islandHandleSize', [[40,'sizeS'],[64,'sizeM'],[96,'sizeL']]], ['islandNotes', [[true,'on'],[false,'off']]],
  ['islandDelay', [[1,''],[2,''],[4,''],[8,'']]], ['islandNow', [[true,'on'],[false,'off']]], ['islandNext', [[true,'on'],[false,'off']]], ['islandTimer', [[true,'on'],[false,'off']]], ['islandActions', [[true,'on'],[false,'off']]],
  ['alertsOn', [[true,'on'],[false,'off']]], ['leadMin', [[5,''],[10,''],[15,''],[30,'']]], ['repeat', [[0,'off'],[5,''],[10,'']]],
  ['sound', [[true,'on'],[false,'off']]], ['balloon', [[true,'on'],[false,'off']]]
];

// ---- Constants & helpers (timeline = 12:00 AM -> 11:59 PM) ----
let HOUR_PX = 64;
const START_H = 0, END_H = 24, SNAP = 15, MIN_LEN = 15, LBL = 96, MIN0 = 0, MIN1 = 1440;
const iso = d => `${d.getFullYear()}-${String(d.getMonth()+1).padStart(2,'0')}-${String(d.getDate()).padStart(2,'0')}`;
const parseIso = s => { const [y, m, d] = s.split('-').map(Number); return new Date(y, m - 1, d); };
const addDays = (d, n) => { const x = new Date(d); x.setDate(x.getDate() + n); return x; };
const snap = m => { const st = HOUR_PX >= 120 ? 5 : SNAP; return Math.round(m / st) * st; };
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const px = m => (m - MIN0) / 60 * HOUR_PX;
const pad = n => String(n).padStart(2, '0');
const hrs = m => (m / 60).toFixed(m % 60 ? 1 : 0);
function fmt(m){
  if (m >= 1440) m = 1439;
  const h = Math.floor(m / 60), mm = pad(m % 60);
  return S.timeFmt === '24' ? `${pad(h)}:${mm}` : `${h % 12 || 12}:${mm} ${h < 12 ? t('am') : t('pm')}`;
}
const tickLbl = h => S.timeFmt === '24' ? pad(h) : `${h % 12 || 12} ${h < 12 ? t('am') : t('pm')}`;
const weekStart = d => { const x = new Date(d); x.setHours(0,0,0,0); x.setDate(x.getDate() - ((x.getDay() - S.weekStart + 7) % 7)); return x; };
function toast(k){ const el = $('toast'); el.textContent = t(k); el.classList.add('on'); clearTimeout(toast.t); toast.t = setTimeout(() => el.classList.remove('on'), 1800); }
function $(id){ return document.getElementById(id); }
const loc = () => S.lang === 'ar' ? 'ar-EG' : 'en-US';

let view = 'week', current = new Date(), types = [], subs = [], blocks = [], events = [], reminders = [], tmap = {}, drag = null, R = null;
const overlaps = (date, s, e, ignore) => blocks.some(b => b.id !== ignore && b.date === date && s < b.endMin && e > b.startMin);

// Pending reminders grouped by local calendar day (yyyy-mm-dd), sorted by time.
const remMin = r => { const d = new Date(r.dueAt); return d.getHours() * 60 + d.getMinutes(); };
const remText = r => r.title || t('remWord');
const remNote = r => `${t('remWord')} · ${fmt(remMin(r))} · ${remText(r)}`;
function remindersByDay(){
  const by = {};
  for (const r of reminders){
    if (r.status !== 'Pending') continue;
    const d = new Date(r.dueAt), k = iso(d);
    (by[k] ??= []).push(r);
  }
  for (const k in by) by[k].sort((a, b) => a.dueAt - b.dueAt);
  return by;
}

function rangeOf(){
  const c = new Date(current); c.setHours(0,0,0,0);
  if (view === 'week' || isTime()) { const s = weekStart(c), e = addDays(s, 6); return { s, e, fs: s, fe: e }; }
  if (view === 'month') { const s = new Date(c.getFullYear(), c.getMonth(), 1), e = new Date(c.getFullYear(), c.getMonth() + 1, 0), fs = weekStart(s); return { s, e, fs, fe: addDays(fs, 41) }; }
  return { s: new Date(c.getFullYear(), 0, 1), e: new Date(c.getFullYear(), 11, 31), fs: new Date(c.getFullYear(), 0, 1), fe: new Date(c.getFullYear(), 11, 31) };
}

function applyStatic(){
  const r = document.documentElement, rtl = S.lang === 'ar', st = r.style;
  r.lang = S.lang; r.dir = rtl ? 'rtl' : 'ltr'; r.dataset.theme = S.theme;
  st.setProperty('--dir', r.dir); st.setProperty('--hour', HOUR_PX + 'px'); st.setProperty('--rowh', S.rowH + 'px');
  st.setProperty('--sb', S.sbSize + 'px'); st.setProperty('--r', S.radius + 'px');
  // The Space theme's primary color is black, so every surface derived from it stays neutral black.
  const primary = S.theme === 'space' ? '#000000' : S.accent === 'auto' ? (S.theme === 'light' ? '#376FE8' : '#6D9BFF') : S.accent;
  st.setProperty('--accent', primary); st.setProperty('--accent-rgb', hexRgb(primary));
  const [cr, cg, cb] = hexRgb(primary).split(',').map(Number); st.setProperty('--on-accent', (0.299 * cr + 0.587 * cg + 0.114 * cb) > 168 ? '#10141A' : '#FFFFFF');
  st.setProperty('--accent-soft', `color-mix(in srgb, ${primary} 16%, transparent)`);
  const page = isPage();
  $('bottom').style.display = (S.showStats && !page) ? '' : 'none';
  document.querySelectorAll('[data-i18n]').forEach(el => el.textContent = t(el.dataset.i18n));
  document.querySelectorAll('[data-i18n-title]').forEach(el => el.title = t(el.dataset.i18nTitle));
  document.querySelectorAll('[data-ar]').forEach(el => el[el.tagName === 'INPUT' ? 'placeholder' : 'textContent'] = rtl ? el.dataset.ar : el.dataset.en);
  $('blkEditBtn').innerHTML = ic('pencil'); if (window.refreshPickers) refreshPickers();
  $('prev').innerHTML = ic(rtl ? 'chevron-right' : 'chevron-left'); $('next').innerHTML = ic(rtl ? 'chevron-left' : 'chevron-right'); $('gear').innerHTML = ic('settings');
  for (const id of ['prev', 'today', 'next']) $(id).style.display = page ? 'none' : '';
  $('range').style.visibility = page ? 'hidden' : '';
  $('zVal').textContent = Math.round(HOUR_PX / 64 * 100) + '%';
  document.querySelectorAll('#views button').forEach(b => b.classList.toggle('on', b.dataset.v === view));
  $('zoomBox').style.visibility = view === 'week' ? 'visible' : 'hidden';
  $('grid').style.display = view === 'week' ? '' : 'none'; $('cal').style.display = view === 'month' || view === 'year' ? '' : 'none';
  $('timersView').style.display = view === 'timers' ? '' : 'none';
  $('remView').style.display = view === 'reminders' ? '' : 'none';
  $('statsView').style.display = view === 'stats' ? '' : 'none';
  $('notesView').style.display = view === 'notes' ? '' : 'none';
  $('top').style.display = page ? 'none' : '';
  if (page) $('bottom').style.display = 'none';
  spaceTheme(S.theme === 'space');
}

// ---- Space theme: slow glowing stars of many sizes, plus a shooting star every 30s-2min ----
const starCanvas = document.getElementById('stars');
let spaceOn = false, spaceRaf = 0, spaceCtx = null, spaceStars = [], spaceDpr = 1, spaceLast = 0;
let meteors = [], nextMeteor = 0, glowSprite = null;
function starGlow(){
  if (glowSprite) return glowSprite;
  const c = document.createElement('canvas'); c.width = c.height = 128;
  const x = c.getContext('2d');
  const g = x.createRadialGradient(64, 64, 0, 64, 64, 64);
  g.addColorStop(0, 'rgba(255,255,255,1)');
  g.addColorStop(.22, 'rgba(224,238,255,.6)');
  g.addColorStop(.55, 'rgba(165,195,255,.18)');
  g.addColorStop(1, 'rgba(150,180,255,0)');
  x.fillStyle = g; x.fillRect(0, 0, 128, 128);
  return glowSprite = c;
}
function spaceReset(){
  if (!starCanvas) return;
  spaceDpr = Math.min(2, window.devicePixelRatio || 1);
  const w = Math.max(1, innerWidth), h = Math.max(1, innerHeight);
  starCanvas.width = Math.round(w * spaceDpr); starCanvas.height = Math.round(h * spaceDpr);
  starCanvas.style.width = w + 'px'; starCanvas.style.height = h + 'px';
  spaceCtx = starCanvas.getContext('2d');
  const n = Math.min(95, Math.max(40, Math.round(w * h / 26000)));
  spaceStars = Array.from({ length: n }, () => {
    // mostly small dots, a few noticeably larger and brighter ones
    let r = .5 + Math.pow(Math.random(), 2.2) * 2.2;
    if (Math.random() < .07) r *= 1.7;
    return { x: Math.random() * w, y: Math.random() * h, r,
      v: 2 + Math.random() * 8, a: .45 + Math.random() * .55, p: Math.random() * Math.PI * 2 };
  });
  meteors = [];
  nextMeteor = performance.now() + 10000 + Math.random() * 5000;
  spaceLast = 0;
}
function spawnMeteor(w, h){
  const left = Math.random() < .5, sp = 280 + Math.random() * 260;
  return { x: w * (left ? .55 + Math.random() * .4 : .05 + Math.random() * .4), y: h * Math.random() * .3,
    vx: (left ? -1 : 1) * sp * .72, vy: sp * .5, life: 0, ttl: .9 + Math.random() * .6, len: 110 + Math.random() * 70 };
}
function spaceDraw(t){
  if (!spaceOn) return;
  const dt = spaceLast ? Math.min(.06, (t - spaceLast) / 1000) : 0; spaceLast = t;
  const w = innerWidth, h = innerHeight, ctx = spaceCtx, glow = starGlow();
  ctx.setTransform(spaceDpr, 0, 0, spaceDpr, 0, 0);
  ctx.clearRect(0, 0, w, h);
  ctx.globalCompositeOperation = 'lighter';
  ctx.fillStyle = '#fff';
  for (const s of spaceStars){
    s.y -= s.v * dt; s.x += s.v * dt * .16;
    if (s.y < -6) { s.y = h + 6; s.x = Math.random() * w; }
    if (s.x > w + 6) s.x = -6;
    const tw = .55 + .45 * Math.sin(t / 1500 + s.p);
    if (s.r > 1.15){ // soft halo, strongest on the biggest stars
      const gs = s.r * 11;
      ctx.globalAlpha = Math.min(.85, s.a * tw * .8);
      ctx.drawImage(glow, s.x - gs / 2, s.y - gs / 2, gs, gs);
    }
    ctx.globalAlpha = s.a * tw;
    ctx.beginPath(); ctx.arc(s.x, s.y, s.r, 0, Math.PI * 2); ctx.fill();
  }
  if (!meteors.length && t >= nextMeteor){
    meteors.push(spawnMeteor(w, h));
    nextMeteor = t + 10000 + Math.random() * 5000;
  }
  for (const m of meteors){
    m.life += dt; m.x += m.vx * dt; m.y += m.vy * dt;
    const p = m.life / m.ttl, fade = Math.sin(Math.PI * Math.min(1, p));
    const mag = Math.hypot(m.vx, m.vy), ux = m.vx / mag, uy = m.vy / mag;
    const tx = m.x - ux * m.len, ty = m.y - uy * m.len;
    const gr = ctx.createLinearGradient(tx, ty, m.x, m.y);
    gr.addColorStop(0, 'rgba(255,255,255,0)');
    gr.addColorStop(.7, `rgba(210,230,255,${.45 * fade})`);
    gr.addColorStop(1, `rgba(255,255,255,${.95 * fade})`);
    ctx.globalAlpha = 1; ctx.strokeStyle = gr; ctx.lineWidth = 2; ctx.lineCap = 'round';
    ctx.beginPath(); ctx.moveTo(tx, ty); ctx.lineTo(m.x, m.y); ctx.stroke();
    ctx.globalAlpha = .8 * fade;
    ctx.drawImage(glow, m.x - 15, m.y - 15, 30, 30);
    ctx.globalAlpha = fade; ctx.fillStyle = '#fff';
    ctx.beginPath(); ctx.arc(m.x, m.y, 1.8, 0, Math.PI * 2); ctx.fill();
  }
  meteors = meteors.filter(m => m.life < m.ttl && m.x > -80 && m.x < w + 80 && m.y < h + 80);
  ctx.globalCompositeOperation = 'source-over';
  ctx.globalAlpha = 1;
  spaceRaf = requestAnimationFrame(spaceDraw);
}
function spaceTheme(on){
  if (!starCanvas || on === spaceOn) return;
  spaceOn = on; cancelAnimationFrame(spaceRaf); spaceRaf = 0;
  if (!on) { spaceStars = []; meteors = []; spaceCtx = null; return; }
  spaceReset();
  spaceRaf = requestAnimationFrame(spaceDraw);
}
window.addEventListener('resize', () => {
  if (!spaceOn) return;
  cancelAnimationFrame(spaceRaf); spaceReset();
  spaceRaf = requestAnimationFrame(spaceDraw);
}, { passive: true });

// ---- Load & draw ----
async function load(){
  if (view === 'stats') { applyStatic(); return loadStats(); }
  if (view === 'notes') { applyStatic(); return loadNotes(); }
  R = rangeOf();
  const r = await call('getRange', { start: iso(R.fs), end: iso(R.fe) });
  types = r.types; subs = r.subs || []; blocks = r.blocks; events = r.events; reminders = r.reminders || []; tmap = Object.fromEntries(types.map(x => [x.id, x]));
  blocks.forEach(b => tmap[b.typeId] ??= { id: b.typeId, name: '?', color: '#888888' });
  draw();
}

function draw(){
  R = rangeOf(); applyStatic();
  const L = loc(), f = new Intl.DateTimeFormat(L, { day: 'numeric', month: 'long' });
  $('range').textContent = view === 'week' ? `${f.format(R.s)} – ${f.format(R.e)}` : view === 'month' ? new Intl.DateTimeFormat(L, { month: 'long', year: 'numeric' }).format(R.s) : R.s.getFullYear();
  $('lib').innerHTML = types.map(x => `<div class="chip" draggable="true" data-type="${x.id}" style="--c:${x.color}">${ic(x.icon || 'calendar-clock')}<span>${tname(x)}</span><button class="ed" title="${t('editType')}">${ic('pencil')}</button></div>`).join('')
    + `<div class="chip addtype" id="addType">${ic('plus')}${t('newType')}</div>`;
  if (view === 'week') drawWeek(); else if (view === 'month') drawMonth(); else if (view === 'year') drawYear();
  else if (view === 'stats') drawStatsPage(); else if (view === 'notes') drawNotesPage(); else drawTime();
  if (!isPage()) drawStats();
}

function blockHtml(b){
  const tp = tmap[b.typeId], st = b.status || 'Planned', es = events.filter(x => x.blockId === b.id).sort((a, c) => a.timeMin - c.timeMin);
  const evs = es.map(x => `<i class="ev ${x.status}" data-ev="${x.id}" style="left:${(x.timeMin-b.startMin)/60*HOUR_PX}px;width:${Math.max(x.durationMin/60*HOUR_PX,12)}px"></i>`).join('');
  const evWord = s => t({ Confirmed: 'ok', Missed: 'missed', Skipped: 'skipped' }[s] || 'pend');
  const labels = es.map((x, i) => { const nx = es[i + 1], raw = nx ? Math.max((nx.timeMin - x.timeMin) / 60 * HOUR_PX - 4, 24) : 190, w = Math.max(Math.min(raw, (b.endMin - x.timeMin) / 60 * HOUR_PX - 4), 24), name = esc(x.title || t('untitled'));
    return `<div class="evl ${x.status}" data-ev="${x.id}" data-b="${b.id}" data-tip="${esc(`${x.title || t('untitled')}\n${fmt(x.timeMin)} - ${fmt(x.timeMin + x.durationMin)} · ${evWord(x.status)}`)}" style="left:${px(x.timeMin)}px;max-width:${w}px;min-width:${Math.min(Math.max(x.durationMin/60*HOUR_PX,12), w)}px">${name} · ${fmt(x.timeMin)}–${fmt(x.timeMin + x.durationMin)}</div>`; }).join('');
  const icon = { Doing: ic('play'), Done: ic('check'), Cancelled: ic('x') }[st] || '';
  // Quick-info box (same #chartTip as Month/Year) only when the block is too narrow to read its text.
  const widthPx = (b.endMin - b.startMin) / 60 * HOUR_PX;
  let blkTip = '';
  if (widthPx < 170) {
    const lines = [blkLabel(b), new Intl.DateTimeFormat(loc(), { weekday: 'long', day: 'numeric', month: 'long' }).format(parseIso(b.date)),
      `${fmt(b.startMin)} – ${fmt(b.endMin)} · ${hrs(b.endMin - b.startMin)} ${t('h')}`, t('st' + st)];
    es.forEach(x => lines.push(`• ${x.title || t('untitled')} · ${fmt(x.timeMin)} – ${fmt(x.timeMin + x.durationMin)} · ${evWord(x.status)}`));
    if (b.notes) { const d = document.createElement('div'); d.innerHTML = noteToHtml(b.notes); const snip = d.textContent.replace(/\s+/g, ' ').trim();
      if (snip) lines.push(snip.length > 90 ? snip.slice(0, 90) + '…' : snip); }
    blkTip = ` data-tip="${esc(lines.join('\n'))}"`;
  }
  return labels + `<div class="block ${st}" data-id="${b.id}"${blkTip} style="--block-color:${tp.color};left:${px(b.startMin)}px;width:${widthPx}px;background:var(--block-color)">
    <i class="h l" data-h="l"></i><span class="n">${icon}<span class="block-type-icon">${ic(tp.icon || 'calendar-clock')}</span>${blkLabel(b)}${b.notes ? ` <span class="note" title="${t('noteIcon')}">${ic('sticky-note')}</span>` : ''}</span><small>${fmt(b.startMin)} – ${fmt(b.endMin)}</small>${evs}<i class="h r" data-h="r"></i>
    <button class="add" title="${t('addEv')}">${ic('plus')}</button><button class="del" title="${t('del')}">${ic('x')}</button><button class="done" title="${t('stDone')}">${ic('check')}</button></div>`;
}

function drawWeek(){
  const days = [...Array(7)].map((_, i) => addDays(R.s, i)), wd = new Intl.DateTimeFormat(loc(), { weekday: 'long' }), rb = remindersByDay();
  const width = (END_H - START_H) * HOUR_PX, step = HOUR_PX < 40 ? 3 : HOUR_PX < 56 ? 2 : 1;
  let html = `<div class="row head"><div class="lbl"></div><div class="track" style="width:${width}px">` +
    [...Array(END_H - START_H)].map((_, i) => i % step ? '' : `<span class="tick" style="left:${i*HOUR_PX}px">${tickLbl(START_H + i)}</span>`).join('') + `</div></div>`;
  const todayIso = iso(new Date()), now = new Date(), nowMin = now.getHours() * 60 + now.getMinutes();
  for (const d of days){
    const key = iso(d), isToday = key === todayIso;
    const rems = (rb[key] || []).map(r => { const m = remMin(r); return `<div class="rmk" data-rem="${r.id}" data-tip="${esc(remNote(r))}" style="left:${px(m)}px">${ic('clock')}<span>${fmt(m)} · ${esc(remText(r))}</span></div>`; }).join('');
    html += `<div class="row ${isToday ? 'today' : ''}" data-date="${key}"><div class="lbl"><b>${wd.format(d)}</b><span>${d.getDate()}</span></div>
      <div class="track" style="width:${width}px">${rems}${blocks.filter(b => b.date === key).map(blockHtml).join('')}${isToday ? `<div class="now" style="left:${px(nowMin)}px"></div>` : ''}</div></div>`;
  }
  $('grid').innerHTML = html;
}

// Accurate per-day totals: cancelled blocks are listed but never added to planned/done time.
function aggregate(){
  const by = {};
  const ensure = d => by[d] ??= { total: 0, doneMin: 0, types: {}, blocks: 0, doneBlocks: 0, cancelled: 0,
    missed: 0, appts: { Confirmed: 0, Missed: 0, Skipped: 0, Pending: 0 } };
  blocks.forEach(b => {
    const a = ensure(b.date);
    if (b.status === 'Cancelled') { a.cancelled++; return; }
    const m = b.endMin - b.startMin;
    a.total += m; a.blocks++; a.types[b.typeId] = (a.types[b.typeId] || 0) + m;
    if (b.status === 'Done') { a.doneMin += m; a.doneBlocks++; }
  });
  const bm = Object.fromEntries(blocks.map(b => [b.id, b]));
  events.forEach(ev => {
    const b = bm[ev.blockId]; if (!b || b.status === 'Cancelled') return;
    const a = ensure(b.date), k = ev.status === 'Warned' ? 'Pending' : ev.status;
    if (a.appts[k] != null) a.appts[k]++;
    if (ev.status === 'Missed') a.missed++;
  });
  return by;
}

function monthTip(a, rems = []){
  const lines = [];
  if (a){
    lines.push(t('stPlannedVsDone') + ': ' + hrs(a.total) + ' / ' + hrs(a.doneMin) + ' ' + t('h'));
    Object.entries(a.types).sort((x, y) => y[1] - x[1]).forEach(([id, m]) => lines.push('• ' + tname(tmap[id]) + ': ' + hrs(m) + ' ' + t('h')));
    if (a.blocks) lines.push(t('stBlockCount') + ': ' + a.blocks + ' · ' + t('stDoneCount') + ': ' + a.doneBlocks);
    if (a.cancelled) lines.push(t('stCancelled') + ': ' + a.cancelled);
    if (a.missed) lines.push(t('stMissed') + ': ' + a.missed);
  }
  rems.forEach(r => lines.push('⏰ ' + fmt(remMin(r)) + ' · ' + remText(r)));
  return lines.length ? esc(lines.join('\n')) : '';
}

function drawMonth(){
  const wd = new Intl.DateTimeFormat(loc(), { weekday: 'short' }), by = aggregate(), rb = remindersByDay(), todayIso = iso(new Date());
  const dayOfMonth = k => { const d = parseIso(k); return d.getMonth() === R.s.getMonth(); };
  let max = 1, sum = 0, sumDone = 0, sumBlocks = 0, sumDoneB = 0, sumMiss = 0, typeSum = {};
  for (const [k, a] of Object.entries(by)) if (dayOfMonth(k)) { max = Math.max(max, a.total); sum += a.total; sumDone += a.doneMin; sumBlocks += a.blocks; sumDoneB += a.doneBlocks; sumMiss += a.missed; Object.entries(a.types).forEach(([id, m]) => typeSum[id] = (typeSum[id] || 0) + m); }
  let cells = '';
  for (let i = 0; i < 42; i++){
    const d = addDays(R.fs, i), key = iso(d), a = by[key], rems = rb[key] || [], im = d.getMonth() === R.s.getMonth();
    const segs = a ? Object.entries(a.types).sort((x, y) => y[1] - x[1]).map(([id, m]) => `<u style="flex:${m};background:${tmap[id].color}"></u>`).join('') : '';
    const load = a && im ? Math.round(a.total / max * 100) : 0;
    const remIc = rems.length ? `<span class="mclock" title="${esc(rems.map(remNote).join('\n'))}">${ic('clock')}${rems.length > 1 ? rems.length : ''}</span>` : '';
    cells += `<div class="mday ${im ? '' : 'out'} ${key === todayIso ? 'today' : ''} ${a ? 'has' : ''}" data-date="${key}" data-tip="${monthTip(a, rems)}" style="--load:${load}%">
      <div class="mday-h"><b>${d.getDate()}</b><span class="mday-ics">${remIc}${a && a.cancelled ? `<i class="mcancel" title="${t('stCancelled')}"></i>` : ''}</span></div>
      <div class="mbar">${segs}</div>
      <div class="mday-meta"><em>${a ? hrs(a.total) + ' ' + t('h') : ''}</em>${a ? `<small>${a.blocks} ${t('stBlocksUnit')} · ${a.doneBlocks} ${t('stDoneCount')}</small>` : ''}${a && a.missed ? '<s class="miss" title="' + t('stMissed') + '"></s>' : ''}</div>
    </div>`;
  }
  const legend = types.filter(x => typeSum[x.id]).map(x => `<span class="lg"><i style="background:${x.color}"></i>${tname(x)} <b>${hrs(typeSum[x.id])} ${t('h')}</b></span>`).join('');
  const summary = `<div class="mstats">
    <div class="mstat"><span>${t('stTotalTime')}</span><b>${hrs(sum)} ${t('h')}</b><em>${t('stDoneTime')}: ${hrs(sumDone)} ${t('h')}</em></div>
    <div class="mstat"><span>${t('stBlockCount')}</span><b>${sumBlocks}</b><em>${sumDoneB} ${t('stDoneCount')}</em></div>
    <div class="mstat"><span>${t('stCompletion')}</span><b>${sumBlocks ? Math.round(sumDoneB / sumBlocks * 100) : 0}%</b><em>${sumMiss ? sumMiss + ' ' + t('stMissed') : '—'}</em></div>
  </div>${legend ? `<div class="mlegend">${legend}</div>` : ''}`;
  $('cal').innerHTML = summary + `<div class="mgrid">${[...Array(7)].map((_, i) => `<div class="mh">${wd.format(addDays(R.fs, i))}</div>`).join('')}${cells}</div>`;
}

function drawYear(){
  const y = R.s.getFullYear(), by = aggregate(), rb = remindersByDay(), mf = new Intl.DateTimeFormat(loc(), { month: 'long' }), todayIso = iso(new Date());
  let html = '<div class="ygrid">';
  for (let m = 0; m < 12; m++){
    const first = new Date(y, m, 1), n = new Date(y, m + 1, 0).getDate();
    let cells = '<i></i>'.repeat((first.getDay() - S.weekStart + 7) % 7);
    for (let d = 1; d <= n; d++){
      const key = iso(new Date(y, m, d)), a = by[key], rems = rb[key] || [], mins = a ? a.total : 0;
      cells += `<div class="yd ${key === todayIso ? 'today' : ''}" data-date="${key}" data-tip="${monthTip(a, rems)}" title="${mins ? hrs(mins) + ' ' + t('h') : ''}" style="--k:${Math.min(mins / 600, 1) * 85}%">${d}${rems.length ? `<span class="ydrem">${ic('clock')}</span>` : ''}</div>`;
    }
    html += `<div class="ymonth"><h4 data-month="${m}">${mf.format(first)}</h4><div class="ydays">${cells}</div></div>`;
  }
  $('cal').innerHTML = html + '</div>';
}

function extraCards(bs, es){
  const now = new Date(), nd = iso(now), nm = now.getHours() * 60 + now.getMinutes(), bm = Object.fromEntries(bs.map(b => [b.id, b]));
  const later = (d, m) => d > nd || (d === nd && m > nm), open = b => b.status !== 'Done' && b.status !== 'Cancelled';
  const upB = bs.filter(b => open(b) && later(b.date, b.startMin));
  const upE = es.filter(e => (e.status === 'Pending' || e.status === 'Warned') && bm[e.blockId] && later(bm[e.blockId].date, e.timeMin));
  const cand = [...upB.map(b => ({ d: b.date, m: b.startMin, n: blkLabel(b) })), ...upE.map(e => ({ d: bm[e.blockId].date, m: e.timeMin, n: esc(e.title || t('untitled')) }))]
    .sort((a, c) => a.d.localeCompare(c.d) || a.m - c.m);
  const nx = cand[0], lbl = nx ? `${nx.n} · ${new Intl.DateTimeFormat(loc(), { day: 'numeric', month: 'short' }).format(parseIso(nx.d))} ${fmt(nx.m)}` : '';
  return `<div class="sc"><span>${t('sBlocks')}</span><b>${bs.length}</b><em>${bs.filter(b => b.status === 'Done').length} ${t('sDone')}</em></div>`
    + (nx ? `<div class="sc up"><span>${t('sUpcoming')}</span><b>${upB.length} ${t('blkWord')} · ${upE.length} ${t('apptWord')}</b><em>${t('sNext')}: ${lbl}</em></div>` : '');
}

function drawStats(){
  const lo = iso(R.s), hi = iso(R.e), bs = blocks.filter(b => b.date >= lo && b.date <= hi && b.status !== 'Cancelled'), sum = {}; let total = 0;
  bs.forEach(b => { const m = b.endMin - b.startMin; sum[b.typeId] = (sum[b.typeId] || 0) + m; total += m; });
  const ids = new Set(bs.map(b => b.id)), es = events.filter(e => ids.has(e.blockId));
  const cnt = ss => es.filter(e => ss.includes(e.status)).length;
  $('stats').innerHTML = `<div class="sc big"><span>${t({ week:'stW', month:'stM', year:'stY' }[view])}</span><b>${hrs(total)} ${t('h')}</b><em>${bs.filter(b => b.status === 'Done').length} / ${bs.length} ${t('stDoneCount')}</em></div>` + extraCards(bs, es)
    + types.map(x => { const m = sum[x.id] || 0;
      const subLines = subsOf(x.id).map(s => { const sm = bs.filter(b => b.subId === s.id).reduce((a, b) => a + b.endMin - b.startMin, 0);
        return sm ? `<div class="subline"><span>${esc(s.name)}</span><b>${hrs(sm)} ${t('h')}</b></div>` : ''; }).join('');
      return `<div class="sc" style="--stat-fill:${x.color}"><span>${ic(x.icon || 'calendar-clock')} ${tname(x)}</span><b>${hrs(m)} ${t('h')}</b><div class="bar"><u style="width:${total ? m/total*100 : 0}%;background:${x.color}"></u></div>${subLines}</div>`; }).join('')
    + `<div class="sc"><span>${t('appts')}</span><div class="cnts">${[[['Confirmed'],'Confirmed','ok'],[['Missed'],'Missed','missed'],[['Skipped'],'Skipped','skipped'],[['Pending','Warned'],'Pending','pend']]
      .map(([ss, c, k]) => `<em><i class="dot ${c}"></i>${cnt(ss)} ${t(k)}</em>`).join('')}</div></div>`;
}

// ---- Views & navigation ----
$('views').addEventListener('click', e => {
  const b = e.target.closest('button'); if (!b) return;
  view = b.dataset.v;
  if (view === 'stats') return openStats();
  if (view === 'notes') return openNotes();
  load();
});
function shift(n){
  if (view === 'week') current = addDays(current, 7 * n);
  else if (view === 'month') { current = new Date(current.getFullYear(), current.getMonth() + n, 1); }
  else current = new Date(current.getFullYear() + n, 0, 1);
  load();
}
$('next').onclick = () => shift(1);
$('prev').onclick = () => shift(-1);
$('today').onclick = () => { current = new Date(); load(); };
$('cal').addEventListener('click', e => {
  const d = e.target.closest('[data-date]'), m = e.target.closest('[data-month]');
  if (d) { current = parseIso(d.dataset.date); view = 'week'; load(); }
  else if (m) { current = new Date(R.s.getFullYear(), +m.dataset.month, 1); view = 'month'; load(); }
});

// ---- Zoom (buttons, slider, Ctrl+wheel) ----
const sc = () => $('scroll');
function setZoom(v, cx){
  v = clamp(Math.round(v), 24, 160); if (v === HOUR_PX) { $('zVal').textContent = Math.round(HOUR_PX / 64 * 100) + '%'; return; }
  const r = sc().getBoundingClientRect(); cx = cx ?? r.left + r.width / 2;
  const anchor = (sc().scrollLeft + cx - r.left - LBL) / HOUR_PX * 60;
  HOUR_PX = v; draw();
  sc().scrollLeft = anchor / 60 * HOUR_PX - (cx - r.left - LBL);
  clearTimeout(setZoom.t); setZoom.t = setTimeout(() => { S.zoom = HOUR_PX; call('saveSettings', S); }, 400);
}
$('zIn').onclick = () => setZoom(HOUR_PX * 1.25);
$('zReset').onclick = () => setZoom(64, sc().getBoundingClientRect().left + sc().getBoundingClientRect().width / 2);
$('zOut').onclick = () => setZoom(HOUR_PX / 1.25);

$('scroll').addEventListener('wheel', e => { if (e.ctrlKey && view === 'week') { e.preventDefault(); setZoom(HOUR_PX * (e.deltaY < 0 ? 1.15 : 1 / 1.15), e.clientX); } }, { passive: false });

// ---- Block types: drag from library + add/edit dialog ----
const grid = $('grid');
$('lib').addEventListener('dragstart', e => { const c = e.target.closest('.chip[data-type]'); if (c) e.dataTransfer.setData('text/plain', c.dataset.type); });
let tpCtx = null;
function openTp(tp){
  tpCtx = tp; $('tpH').textContent = t(tp ? 'tpEdit' : 'tpNew');
  $('tpName').value = tp ? tp.name : ''; $('tpColor').value = tp ? tp.color : '#5B8DEF'; $('tpColorValue').textContent = $('tpColor').value.toUpperCase();
  selectedTypeIcon = tp?.icon || 'calendar-clock'; drawTypeIcons(); $('tpDel').style.display = tp ? '' : 'none'; renderTpSubs(); $('tpDlg').showModal();
}
$('lib').addEventListener('click', e => {
  if (e.target.closest('.addtype')) return openTp(null);
  if (e.target.classList.contains('ed')) openTp(tmap[+e.target.closest('.chip').dataset.type]);
});
$('tpCancel').onclick = () => $('tpDlg').close();
let selectedTypeIcon = 'calendar-clock';
const TYPE_ICONS = ['calendar-clock','book-open','briefcase','dumbbell','coffee','code','heart','target','timer','bell','sticky-note','history','play','check'];
function drawTypeIcons(){ $('tpIcons').innerHTML = TYPE_ICONS.map(n => `<button type="button" class="icon-choice ${n===selectedTypeIcon?'on':''}" data-icon="${n}" title="${n}">${ic(n)}</button>`).join(''); }
$('tpIcons').addEventListener('click', e => { const b=e.target.closest('[data-icon]'); if(!b)return; selectedTypeIcon=b.dataset.icon; drawTypeIcons(); });
$('tpColor').addEventListener('input', () => $('tpColorValue').textContent = $('tpColor').value.toUpperCase());
$('tpSave').onclick = async () => {
  const name = $('tpName').value.trim(); if (!name) return;
  await call('saveType', { id: tpCtx ? tpCtx.id : 0, name, color: $('tpColor').value, icon:selectedTypeIcon }); $('tpDlg').close(); load();
};
$('tpDel').onclick = async () => { if (!await askDel()) return; if (!(await call('deleteType', { id: tpCtx.id }))) return toast('typeUsed'); $('tpDlg').close(); load(); };

// Subcategories of the type being edited: add, rename (edit the field), delete.
function renderTpSubs(){
  const has = !!tpCtx, list = has ? subsOf(tpCtx.id) : [];
  $('tpSubHint').style.display = has ? 'none' : '';
  $('tpSubHint').textContent = t('subSaveFirst');
  $('tpSubAddRow').style.display = has ? '' : 'none';
  $('tpSubName').placeholder = t('subNamePh');
  $('tpSubs').innerHTML = list.map(s => `<div class="tp-sub-row"><input data-sub="${s.id}" value="${esc(s.name)}" dir="auto"><button type="button" class="tp-sub-del" data-subdel="${s.id}" title="${t('del')}">${ic('trash-2')}</button></div>`).join('');
}
async function refreshTpSubs(){ await load(); if (tpCtx) tpCtx = tmap[tpCtx.id] || tpCtx; renderTpSubs(); }
$('tpSubAdd').onclick = async () => {
  if (!tpCtx) return; const name = $('tpSubName').value.trim(); if (!name) return;
  await call('saveSubcategory', { id: 0, typeId: tpCtx.id, name }); $('tpSubName').value = ''; await refreshTpSubs(); $('tpSubName').focus();
};
$('tpSubName').addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); $('tpSubAdd').click(); } });
$('tpSubs').addEventListener('change', async e => {
  const inp = e.target.closest('input[data-sub]'); if (!inp) return;
  const cur = subs.find(s => s.id === +inp.dataset.sub), name = inp.value.trim();
  if (!cur || !name || name === cur.name) { if (cur) inp.value = cur.name; return; }
  await call('saveSubcategory', { id: cur.id, typeId: cur.typeId, name }); await refreshTpSubs();
});
$('tpSubs').addEventListener('click', async e => {
  const b = e.target.closest('[data-subdel]'); if (!b) return;
  if (!await askDel()) return;
  if (!(await call('deleteSubcategory', { id: +b.dataset.subdel }))) return toast('subUsed');
  await refreshTpSubs();
});

// ---- Drop onto timeline ----
grid.addEventListener('dragover', e => { const tr = e.target.closest('.track'); if (tr && !tr.closest('.head')) { e.preventDefault(); tr.classList.add('over'); } });
grid.addEventListener('dragleave', e => { const tr = e.target.closest('.track'); if (tr) tr.classList.remove('over'); });
grid.addEventListener('drop', async e => {
  const track = e.target.closest('.track'); if (!track || track.closest('.head')) return;
  e.preventDefault(); track.classList.remove('over');
  const typeId = +e.dataTransfer.getData('text/plain'); if (!typeId) return;
  const date = track.closest('.row').dataset.date, len = S.blockLen;
  const s = clamp(snap((e.clientX - track.getBoundingClientRect().left) / HOUR_PX * 60), MIN0, MIN1 - len);
  if (overlaps(date, s, s + len)) return toast('clash');
  const nb = await call('addBlock', { typeId, date, startMin: s, endMin: s + len }); await load(); record(nb.id, null, snapshot(nb.id));
  // Dropping a block opens its dialog right away, so a subcategory and/or note can be set immediately.
  const fresh = blocks.find(x => x.id === nb.id);
  if (fresh) { openBlk(fresh); editBlk(); }
});

// ---- Move / resize ----
grid.addEventListener('pointerdown', e => {
  const el = e.target.closest('.block'); if (!el || e.target.closest('.del,.add,.done,.ev') || e.button !== 0) return;
  const b = blocks.find(x => x.id === +el.dataset.id);
  drag = { el, b, o: { ...b }, x0: e.clientX, y0: e.clientY, moved: false, before: snapshot(b.id), mode: e.target.dataset.h || 'm' };
  el.classList.add('drag'); el.setPointerCapture(e.pointerId);
});
window.addEventListener('pointermove', e => {
  if (!drag) return;
  if (!drag.moved) {
    if (Math.abs(e.clientX - drag.x0) < 4 && Math.abs(e.clientY - drag.y0) < 4) return;
    drag.moved = true; document.querySelectorAll(`.evl[data-b="${drag.b.id}"]`).forEach(l => l.style.visibility = 'hidden');
  }
  const { b, o, mode } = drag, dm = snap((e.clientX - drag.x0) / HOUR_PX * 60);
  if (mode === 'l') b.startMin = clamp(o.startMin + dm, MIN0, o.endMin - MIN_LEN);
  else if (mode === 'r') b.endMin = clamp(o.endMin + dm, o.startMin + MIN_LEN, MIN1);
  else {
    const len = o.endMin - o.startMin;
    b.startMin = clamp(o.startMin + dm, MIN0, MIN1 - len); b.endMin = b.startMin + len;
    const row = document.elementsFromPoint(e.clientX, e.clientY).find(x => x.classList && x.classList.contains('row') && x.dataset.date);
    if (row && row.dataset.date !== b.date) { b.date = row.dataset.date; row.querySelector('.track').appendChild(drag.el); }
  }
  drag.el.style.left = px(b.startMin) + 'px';
  drag.el.style.width = (b.endMin - b.startMin) / 60 * HOUR_PX + 'px';
  drag.el.querySelector('small').textContent = `${fmt(b.startMin)} – ${fmt(b.endMin)}`;
});
window.addEventListener('pointerup', async () => {
  if (!drag) return;
  const { b, o, mode, moved, before } = drag; drag = null;
  if (!moved) { draw(); if (mode === 'm') openBlk(b); return; }
  const evOut = mode !== 'm' && events.some(x => x.blockId === b.id && (x.timeMin < b.startMin || x.timeMin + x.durationMin > b.endMin));
  if (evOut || overlaps(b.date, b.startMin, b.endMin, b.id)) { Object.assign(b, o); toast(evOut ? 'evOut' : 'clash2'); draw(); return; }
  if (b.date === o.date && b.startMin === o.startMin && b.endMin === o.endMin) { draw(); return; }
  await call('updateBlock', { id: b.id, date: b.date, startMin: b.startMin, endMin: b.endMin });
  await load(); record(b.id, before, snapshot(b.id));
});

// ---- Delete block / appointment dialog ----
grid.addEventListener('click', async e => {
  if (e.target.closest('.rmk')) { view = 'reminders'; return load(); }
  const lb = e.target.closest('.evl');
  if (lb) { const ev = events.find(x => x.id === +lb.dataset.ev); return openEv(ev, blocks.find(x => x.id === ev.blockId)); }
  const blk = e.target.closest('.block'); if (!blk) return;
  const b = blocks.find(x => x.id === +blk.dataset.id);
  if (e.target.classList.contains('done')) { if (b.status === 'Done') return; const before = snapshot(b.id); await call('updateBlock', { id: b.id, date: b.date, startMin: b.startMin, endMin: b.endMin, status: 'Done' }); await load(); record(b.id, before, snapshot(b.id)); }
  else if (e.target.classList.contains('del')) { if (!await askDel()) return; const before = snapshot(b.id); await call('deleteBlock', { id: b.id }); record(b.id, before, null); load(); }
  else if (e.target.classList.contains('add')) openEv(null, b);
  else if (e.target.classList.contains('ev')) openEv(events.find(x => x.id === +e.target.dataset.ev), b);
});
let evCtx = null;
const hhmm = m => `${pad(Math.floor(m / 60))}:${pad(m % 60)}`;
function openEv(ev, b){
  evCtx = { ev, b }; $('evH').textContent = t(ev ? 'evEdit' : 'evNew'); $('evTitle').value = ev ? ev.title : '';
  $('evTime').value = hhmm(ev ? ev.timeMin : clamp(snap((b.startMin + b.endMin) / 2 - 8), b.startMin, b.endMin - 15));
  $('evDur').innerHTML = [10, 15, 20, 30].map(m => `<option value="${m}">${m} ${t('min')}</option>`).join('');
  $('evDur').value = ev ? ev.durationMin : 15; $('evDel').style.display = ev ? '' : 'none';
  const busy = events.filter(x => x !== ev && blocks.find(k => k.id === x.blockId && k.date === b.date)).sort((a, c) => a.timeMin - c.timeMin);
  $('evBusy').textContent = busy.length ? `${t('busy')}: ` + busy.map(x => `${fmt(x.timeMin)}–${fmt(x.timeMin + x.durationMin)}`).join(' ، ') : '';
  $('evDlg').showModal();
}
$('evCancel').onclick = () => $('evDlg').close();
$('evDel').onclick = async () => { if (!await askDel()) return; const bid = evCtx.b.id, before = snapshot(bid); await call('deleteEvent', { id: evCtx.ev.id }); $('evDlg').close(); await load(); record(bid, before, snapshot(bid)); };
$('evSave').onclick = async () => {
  const { ev, b } = evCtx, [hh, mm] = $('evTime').value.split(':').map(Number), tm = hh * 60 + mm, dur = +$('evDur').value;
  if (isNaN(tm) || tm < b.startMin || tm + dur > b.endMin) return toast('evOut');
  const sameDay = x => { const bb = blocks.find(k => k.id === x.blockId); return bb && bb.date === b.date; };
  if (events.some(x => x.id !== (ev ? ev.id : 0) && sameDay(x) && tm < x.timeMin + x.durationMin && tm + dur > x.timeMin)) return toast('evClash');
  const before = snapshot(b.id);
  const r = await call('saveEvent', { id: ev ? ev.id : 0, blockId: b.id, timeMin: tm, durationMin: dur, title: $('evTitle').value.trim() });
  if (!r) return toast('evClash');
  $('evDlg').close(); await load(); record(b.id, before, snapshot(b.id));
};

// ---- Settings dialog ----
const CATS = [['general', 'settings', 'عام', 'General', ['lang','timeFmt','weekStart','startup','quitOnClose']], ['look', 'palette', 'المظهر', 'Appearance', ['theme','accent','rowH','radius','sbSize','showStats']],
  ['blocks', 'calendar-clock', 'البلوكس', 'Blocks', ['blockLen']], ['alerts', 'bell', 'التنبيهات', 'Alerts', ['alertsOn','leadMin','repeat','sound','balloon']],
  ['island', 'sparkles', 'الجزيرة العلوية', 'Top island', ['popupOn']],
  ['data', 'database', 'البيانات', 'Data', []]];
let cat = 'general';
const catScroll = {};
let drawnCat = null;
const setLabel = (k, v, l) => k === 'blockLen' ? `${v / 60} ${t('h')}` : ((k === 'leadMin' || k === 'repeat') && v ? `${v} ${t('min')}` : k === 'islandDelay' ? `${v} ${t('sec')}` : (T()[l] ?? l));
function islandsHtml(){
  const onoff = [[true, t('on')], [false, t('off')]];
  const seg = (p, k, opts) => `<div class="seg">${opts.map(([v, l]) => `<button type="button" data-island="${p.id}" data-k="${k}" data-v="${v}" class="${String(p[k]) === String(v) ? 'on' : ''}">${l}</button>`).join('')}</div>`;
  const row = (p, k, label, opts) => `<div class="island-row"><label>${label}</label>${seg(p, k, opts)}</div>`;
  const cards = S.islands.map((p, i) => `<div class="island-card">
    <div class="island-card-h"><input data-island-name="${p.id}" value="${esc(p.name || '')}" placeholder="${t('islandWord')} ${i + 1}" dir="auto">
    <button type="button" data-island-preview="${p.id}" class="pri">${ic('sparkles')}${t('previewIsland')}</button>
    <button type="button" data-island-del="${p.id}" class="tp-sub-del" title="${t('del')}" ${S.islands.length <= 1 ? 'disabled' : ''}>${ic('trash-2')}</button></div>
    ${row(p, 'pos', t('islandPos'), [['left', t('pLeft')], ['center', t('pCenter')], ['right', t('pRight')]])}
    ${row(p, 'shape', t('islandShape'), [['round', t('shRound')], ['pill', t('shPill')], ['notch', t('shNotch')]])}
    ${row(p, 'width', t('islandWidth'), [[380, t('wS')], [440, t('wM')], [520, t('wL')]])}
    ${row(p, 'handle', t('islandHandle'), onoff)}
    ${row(p, 'handleSize', t('islandHandleSize'), [[40, t('sizeS')], [64, t('sizeM')], [96, t('sizeL')]])}
    ${row(p, 'showAfter', t('islandShowAfter'), [[0, '0 ' + t('sec')], [1, '1 ' + t('sec')], [2, '2 ' + t('sec')], [3, '3 ' + t('sec')], [5, '5 ' + t('sec')]])}
    ${row(p, 'delay', t('islandDelay'), [[1, '1 ' + t('sec')], [2, '2 ' + t('sec')], [4, '4 ' + t('sec')], [8, '8 ' + t('sec')]])}
    <div class="island-group">${t('islandSections')}</div>
    ${row(p, 'now', t('islandNow'), onoff)}${row(p, 'next', t('islandNext'), onoff)}${row(p, 'notes', t('islandNotes'), onoff)}${row(p, 'reminders', t('islandReminders'), onoff)}${row(p, 'timer', t('islandTimer'), onoff)}
    <div class="island-group">${t('islandButtons')}</div>
    ${row(p, 'btnTimer', t('btnTimerL'), onoff)}${row(p, 'btnReminder', t('btnReminderL'), onoff)}${row(p, 'btnFast', t('btnFastL'), onoff)}${row(p, 'btnNote', t('btnNoteL'), onoff)}
  </div>`).join('');
  return cards + `<button type="button" id="islandAdd" class="pri">${ic('plus')}${t('islandNew')}</button>`;
}
function drawSettings(){
  const oldPane = $('setBody').querySelector('.spane');
  if (oldPane && drawnCat) catScroll[drawnCat] = oldPane.scrollTop;
  const ar = S.lang === 'ar', cur = CATS.find(c => c[0] === cat);
  const rows = SET.filter(([k]) => cur[4].includes(k)).map(([k, opts]) => `<div class="srow"><label>${t(k)}</label><div class="seg">${opts.map(([v, l]) => {
    const on = String(S[k]) === String(v) ? 'on' : '';
    if (k === 'accent' && v !== 'auto') return `<button data-k="${k}" data-v="${v}" class="sw ${on}" style="background:${v}"></button>`;
    return `<button data-k="${k}" data-v="${v}" class="${on}">${setLabel(k, v, l)}</button>`; }).join('')}</div></div>`).join('');
  const tests = cat !== 'alerts' ? '' : `<div class="srow"><label>${t('testAlert')}</label><div class="seg">${[['Warned', t('testY'), '#F2C94C'], ['Missed', t('testR'), '#E5484D'], ['Done', ar ? 'الأخضر' : 'Green', '#30A46C'], ['Fast', ar ? 'لون التمييز' : 'Primary', 'var(--accent)']].map(([k, n, c]) => `<button data-test="${k}"><i class="dot" style="background:${c}"></i>${n}</button>`).join('')}</div></div>
    <div class="srow"><label>${t('alarmTest')}</label><div class="seg"><button data-test="TimerAlarm"><i class="dot" style="background:var(--accent)"></i>${t('timerAlarm')}</button><button data-test="ReminderAlarm"><i class="dot" style="background:#E8AD43"></i>${t('reminderAlarm')}</button></div><p class="sub">${t('alarmHint')}</p></div>`;
  const island = cat !== 'island' ? '' : `<p class="hint">${t('islandHint')}</p>${islandsHtml()}`;
  const data = cat !== 'data' ? '' : `<div class="sdata"><h3>${t('dataTitle')}</h3><p>${t('dataText')}</p>
    <button data-data="export" class="pri">${ic('download')}${t('exportBtn')}</button><button data-data="import">${ic('upload')}${t('importBtn')}</button><button data-data="folder">${ic('folder')}${t('openFolder')}</button></div>`;
  $('setBody').innerHTML = `<nav>${CATS.map(c => `<button data-cat="${c[0]}" class="${c[0] === cat ? 'on' : ''}">${ic(c[1])}<span>${ar ? c[2] : c[3]}</span></button>`).join('')}</nav><div class="spane"><h4>${ar ? cur[2] : cur[3]}</h4>${island}${rows}${tests}${data}</div>`;
  // Rebuilding the pane resets its scroll; put it back where this category was left.
  drawnCat = cat;
  const pane = $('setBody').querySelector('.spane'); if (pane) pane.scrollTop = catScroll[cat] || 0;
}
$('gear').onclick = () => { drawSettings(); $('setDlg').showModal(); };
$('setClose').onclick = () => $('setDlg').close();
$('setBody').addEventListener('click', async e => {
  const b = e.target.closest('button'); if (!b) return;
  if (b.dataset.cat) { const p = $('setBody').querySelector('.spane'); if (p) catScroll[cat] = p.scrollTop; cat = b.dataset.cat; return drawSettings(); }
  if (b.dataset.test) return call('testAlert', { kind: b.dataset.test });
  if (b.dataset.data) return dataAction(b.dataset.data);
  if (b.id === 'islandAdd') { S.islands.push(newIslandProfile()); await call('saveSettings', S); return drawSettings(); }
  if (b.dataset.islandDel) { if (S.islands.length <= 1 || !await askDel()) return; S.islands = S.islands.filter(x => x.id !== b.dataset.islandDel); await call('saveSettings', S); return drawSettings(); }
  if (b.dataset.islandPreview) return call('previewIsland', { id: b.dataset.islandPreview });
  if (b.dataset.island) { const p = S.islands.find(x => x.id === b.dataset.island); if (!p) return;
    const raw = b.dataset.v; p[b.dataset.k] = raw === 'true' ? true : raw === 'false' ? false : /^-?\d+(\.\d+)?$/.test(raw) ? +raw : raw;
    await call('saveSettings', S); return drawSettings(); }
  const k = b.dataset.k, raw = b.dataset.v;
  S[k] = typeof DEF[k] === 'number' ? +raw : typeof DEF[k] === 'boolean' ? raw === 'true' : raw;
  await call('saveSettings', S); drawSettings();
  if (k === 'weekStart') current = new Date();
  load();
});
$('setBody').addEventListener('change', async e => {
  const inp = e.target.closest('input[data-island-name]'); if (!inp) return;
  const p = S.islands.find(x => x.id === inp.dataset.islandName); if (!p) return;
  p.name = inp.value.trim();
  await call('saveSettings', S);
});
async function dataAction(a){
  if (a === 'folder') return call('openDataFolder');
  if (a === 'export') { const r = await call('exportData'); if (r && r.ok) toast('exported'); return; }
  if (!await ask(t('importAsk'), 'cont')) return;
  const r = await call('importData');
  if (!r || r.cancelled) return;
  if (!r.ok) return toast('importBad');
  S = { ...DEF, ...(await call('getSettings')) }; HOUR_PX = S.zoom || 64; current = new Date(); undoS.length = redoS.length = 0; normalizeIslands();
  drawSettings(); await load(); loadTime(); toast('imported');
}

// ---- Undo / redo (blocks + their appointments) ----
const undoS = [], redoS = [];
function snapshot(id){ const b = blocks.find(x => x.id === id); return b ? { block: { ...b }, events: events.filter(e => e.blockId === id).map(e => ({ ...e })) } : null; }
function record(id, before, after){ if (JSON.stringify(before) === JSON.stringify(after)) return; undoS.push({ id, before, after }); if (undoS.length > 100) undoS.shift(); redoS.length = 0; }
async function applyState(id, st){
  await call('setBlockState', { id, state: st });
  if (st && view === 'week') { const d = parseIso(st.block.date); if (d < R.s || d > R.e) current = d; }
  await load();
}
async function undo(){ const a = undoS.pop(); if (!a) return; redoS.push(a); await applyState(a.id, a.before); toast('undone'); }
async function redo(){ const a = redoS.pop(); if (!a) return; undoS.push(a); await applyState(a.id, a.after); toast('redone'); }
window.addEventListener('keydown', e => {
  if (!(e.ctrlKey || e.metaKey) || drag || /INPUT|TEXTAREA|SELECT/.test(document.activeElement.tagName) || document.activeElement.isContentEditable || document.querySelector('dialog[open]')) return;
  if (e.code === 'KeyZ' && !e.shiftKey) { e.preventDefault(); undo(); }
  else if (e.code === 'KeyY' || (e.code === 'KeyZ' && e.shiftKey)) { e.preventDefault(); redo(); }
});

// ---- Block details: read-only view first, pencil (top-right) switches to edit mode ----
let blkCtx = null, blkRte = null;
const toMin = v => { const [h, m] = v.split(':').map(Number); return h * 60 + m; };
function showBlkView(b){
  const tp = tmap[b.typeId], st = b.status || 'Planned', es = events.filter(x => x.blockId === b.id).sort((a, c) => a.timeMin - c.timeMin);
  const notes = noteToHtml(b.notes), cell = (k, v) => `<div class="bv-cell"><small>${t(k)}</small><b>${v}</b></div>`;
  const pill = { Doing: 'Running', Done: 'Done' }[st] || '';
  $('blkView').innerHTML = `<div class="bv-type"><div class="bv-dot" style="background:${tp.color}">${ic(tp.icon || 'calendar-clock')}</div><div><div class="bv-name">${blkLabel(b)}</div><span class="pill ${pill}">${t('st' + st)}</span></div></div>`
    + `<div class="bv-meta">${cell('blkDate', new Intl.DateTimeFormat(loc(), { weekday: 'long', day: 'numeric', month: 'long' }).format(parseIso(b.date)))}${cell('blkLen', `${hrs(b.endMin - b.startMin)} ${t('h')}`)}${cell('blkStart', fmt(b.startMin))}${cell('blkEnd', fmt(b.endMin))}</div>`
    + (es.length ? `<h4>${t('blkAppts')}</h4><div class="bv-evs">${es.map(x => `<div class="bv-ev"><i class="dot ${x.status}"></i>${esc(x.title || t('untitled'))} · ${fmt(x.timeMin)} – ${fmt(x.timeMin + x.durationMin)}</div>`).join('')}</div>` : '')
    + `<h4>${t('blkNotes')}</h4><div class="notes${notes ? '' : ' empty'}" dir="auto">${notes || t('noNotes')}</div>`;
}
function setBlkMode(edit){
  $('blkView').style.display = $('blkViewBtns').style.display = $('blkEditBtn').style.display = edit ? 'none' : '';
  $('blkForm').style.display = edit ? '' : 'none';
}
function openBlk(b){ blkCtx = b; showBlkView(b); setBlkMode(false); $('blkDlg').showModal(); }
// Rebuild the subcategory options for the currently selected type (row hidden when the type has none).
function fillBlkSubs(subId){
  const list = subsOf(+$('blkType').value);
  $('blkSubRow').style.display = list.length ? '' : 'none';
  $('blkSub').innerHTML = `<option value="0">${t('subNone')}</option>` + list.map(s => `<option value="${s.id}">${esc(s.name)}</option>`).join('');
  $('blkSub').value = list.some(s => s.id === subId) ? String(subId) : '0';
}
$('blkType').addEventListener('change', () => fillBlkSubs(0));
function editBlk(){
  const b = blkCtx;
  $('blkType').innerHTML = types.map(x => `<option value="${x.id}">${tname(x)}</option>`).join(''); $('blkType').value = b.typeId; fillBlkSubs(b.subId || 0);
  $('blkStatus').innerHTML = ['Planned', 'Doing', 'Done', 'Cancelled'].map(s => `<option value="${s}">${t('st' + s)}</option>`).join(''); $('blkStatus').value = b.status || 'Planned';
  $('blkStart').value = hhmm(b.startMin); $('blkEnd').value = hhmm(Math.min(b.endMin, 1439));
  blkRte ??= makeRte($('blkRte')); blkRte.repaint(); blkRte.set(b.notes || '');
  setBlkMode(true);
}
$('blkEditBtn').onclick = editBlk;
$('blkClose').onclick = () => $('blkDlg').close();
$('blkCancel').onclick = () => { if (window.closePickers) closePickers(); showBlkView(blkCtx); setBlkMode(false); };
$('blkDel').onclick = async () => { if (!await askDel()) return; const id = blkCtx.id, before = snapshot(id); await call('deleteBlock', { id }); $('blkDlg').close(); record(id, before, null); load(); };
$('blkSave').onclick = async () => {
  const b = blkCtx, s = $('blkStart').value === hhmm(b.startMin) ? b.startMin : toMin($('blkStart').value);
  const e = $('blkEnd').value === hhmm(Math.min(b.endMin, 1439)) ? b.endMin : toMin($('blkEnd').value);
  if (isNaN(s) || isNaN(e) || e - s < MIN_LEN) return toast('timeBad');
  if (overlaps(b.date, s, e, b.id)) return toast('clash2');
  if (e - s !== b.endMin - b.startMin && events.some(x => x.blockId === b.id && (x.timeMin < s || x.timeMin + x.durationMin > e))) return toast('evOut');
  const before = snapshot(b.id);
  await call('updateBlock', { id: b.id, date: b.date, startMin: s, endMin: e, typeId: +$('blkType').value, subId: +$('blkSub').value, status: $('blkStatus').value, notes: blkRte.get() });
  await load(); record(b.id, before, snapshot(b.id));
  const nb = blocks.find(x => x.id === b.id); if (!nb) return $('blkDlg').close();
  blkCtx = nb; showBlkView(nb); setBlkMode(false);
};

async function init(){
  S = { ...DEF, ...(await call('getSettings')) }; HOUR_PX = S.zoom || 64; current = new Date(); normalizeIslands();
  await load();
  const n = new Date(); sc().scrollLeft = Math.max(0, px(n.getHours() * 60 + n.getMinutes()) - 220);
}

// ---- Drag empty space to pan the timeline ----
let pan = null;
$('scroll').addEventListener('pointerdown', e => {
  if (view !== 'week' || e.button !== 0 || e.target.closest('.block,.evl,.rmk,button') || e.offsetX >= e.target.clientWidth && e.target.id === 'scroll') return;
  pan = { x: e.clientX, y: e.clientY, l: sc().scrollLeft, t: sc().scrollTop }; sc().classList.add('pan'); e.preventDefault();
});
window.addEventListener('pointermove', e => { if (pan) { sc().scrollLeft = pan.l - (e.clientX - pan.x); sc().scrollTop = pan.t - (e.clientY - pan.y); } });
for (const ev of ['pointerup', 'pointercancel']) window.addEventListener(ev, () => { pan = null; sc().classList.remove('pan'); });
$('cfYes').onclick = () => $('cfDlg').close('y');
$('cfNo').onclick = () => $('cfDlg').close();
// keeps the "now" line and upcoming card current
setInterval(() => { if (wv && view === 'week' && !drag && !pan) draw(); }, 30000);
