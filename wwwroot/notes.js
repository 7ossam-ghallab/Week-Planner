// ---- Notes page: quick composer + searchable cards + rich-text editor ----
let notes = [], noteQuery = '', noteEditId = 0, noteCtx = null, noteRte = null;

function openNotes(){
  applyStatic();
  drawNotesPage();
  loadNotes();
}

async function loadNotes(){
  notes = await call('getNotes', { query: noteQuery }) || [];
  if (view === 'notes') drawNotesPage();
}

function noteText(html){
  const d = document.createElement('div');
  d.innerHTML = noteToHtml(html || '');
  return d.textContent.replace(/\s+/g, ' ').trim();
}
function noteDate(n){
  return new Intl.DateTimeFormat(loc(), { day: 'numeric', month: 'short', year: 'numeric' }).format(new Date(n.updatedAt || n.createdAt || Date.now()));
}

function drawNotesPage(){
  if (!$('notesView')) return;
  $('noteNew').innerHTML = ic('plus') + t('noteNew');
  $('noteTitle').placeholder = t('noteTitlePh');
  $('noteBody').placeholder = t('noteBodyPh');
  $('noteSearch').placeholder = t('noteSearchPh');
  $('notesCount').textContent = `${notes.length} ${t('noteCount')}`;
  const list = $('notesList');
  if (!notes.length) {
    list.innerHTML = `<div class="empty-state">${ic('sticky-note')}<b>${noteQuery ? t('noteNoResults') : t('noNotes')}</b><span>${noteQuery ? t('noteSearchPh') : t('noteBodyPh')}</span></div>`;
    return;
  }
  list.innerHTML = notes.map(n => {
    const body = noteText(n.body);
    const snippet = body ? (body.length > 230 ? body.slice(0, 230) + '…' : body) : t('noNotes');
    return `<article class="note-card ${n.pinned ? 'pinned' : ''} ${n.island ? 'in-island' : ''}" data-id="${n.id}">
      <div class="note-card-h"><h4>${esc(n.title || t('untitledNote'))}</h4>
        <button type="button" data-act="island" class="${n.island ? 'on' : ''}" title="${t('noteIsland')}">${ic('sparkles')}</button>
        <button type="button" data-act="pin" title="${n.pinned ? t('noteUnpin') : t('notePin')}">${ic(n.pinned ? 'sticky-note' : 'pin')}</button></div>
      <p>${esc(snippet)}</p>
      <footer><span class="note-date">${n.pinned ? ic('sticky-note') + ' ' + t('pinned') + ' · ' : ''}${noteDate(n)}</span>
        <div class="note-actions"><button type="button" data-act="edit" title="${t('edit')}">${ic('pencil')}</button>
        <button type="button" data-act="del" class="danger-ghost" title="${t('del')}">${ic('trash-2')}</button></div></footer>
    </article>`;
  }).join('');
}

function noteSetMode(edit){
  $('noteView').style.display = edit ? 'none' : '';
  $('noteEditPane').style.display = edit ? '' : 'none';
}

function noteOpenView(n){
  noteCtx = n; noteEditId = 0;
  $('noteVIcon').innerHTML = ic('sticky-note');
  $('noteVTitle').textContent = n.title || t('untitledNote');
  const meta = [`<span class="nv-chip">${ic('clock')}${t('updated')} ${noteDate(n)}</span>`];
  if (n.pinned) meta.unshift(`<span class="nv-chip pin">${ic('sticky-note')}${t('pinned')}</span>`);
  $('noteVMeta').innerHTML = meta.join('');
  const body = $('noteVBody');
  body.innerHTML = noteToHtml(n.body || '');
  const empty = !body.textContent.trim() && !body.querySelector('li,br');
  body.classList.toggle('is-empty', empty);
  body.dataset.empty = t('noNotes');
  $('noteVEdit').innerHTML = ic('pencil') + t('edit');
  $('noteVDel').innerHTML = ic('trash-2') + t('del');
  noteSetMode(false);
  if (!$('noteDlg').open) $('noteDlg').showModal();
}

function noteOpenEditor(n){
  noteCtx = n; noteEditId = n.id;
  $('noteEdTitle').value = n.title || '';
  noteRte ??= makeRte($('noteEdRte'));
  noteRte.repaint(); noteRte.set(n.body || '');
  $('noteEdDel').style.display = '';
  noteSetMode(true);
  if (!$('noteDlg').open) $('noteDlg').showModal();
}

$('notesList').addEventListener('click', async e => {
  const card = e.target.closest('[data-id]'); if (!card) return;
  const n = notes.find(x => x.id === +card.dataset.id); if (!n) return;
  const act = e.target.closest('[data-act]')?.dataset.act;
  if (act === 'pin') { await call('updateNote', { id: n.id, title: n.title, body: n.body, pinned: !n.pinned }); await loadNotes(); return; }
  if (act === 'island') { const ok = await call('setNoteIsland', { id: n.id, island: !n.island }); if (ok === false) return toast('islandFull'); await loadNotes(); return; }
  if (act === 'del') {
    if (!await ask(t('noteDeleteAsk'))) return;
    await call('deleteNote', { id: n.id }); await loadNotes(); return;
  }
  if (act === 'edit') return noteOpenEditor(n);
  if (!act) noteOpenView(n);
});

$('noteSave').onclick = async () => {
  const titleRaw = $('noteTitle').value.trim(), bodyRaw = $('noteBody').value.trim();
  if (!titleRaw && !bodyRaw) return toast('noteEmpty');
  const title = titleRaw || bodyRaw.split(/\r?\n/)[0].slice(0, 80);
  // Stored as plain text: noteToHtml() escapes it and keeps line breaks when rendering.
  await call('addNote', { title, body: bodyRaw });
  $('noteTitle').value = ''; $('noteBody').value = '';
  $('noteComposer').classList.add('hidden');
  await loadNotes(); toast('noteSaved');
};
$('noteClear').onclick = () => { $('noteTitle').value = ''; $('noteBody').value = ''; $('noteComposer').classList.add('hidden'); };
$('noteNew').onclick = () => { $('noteComposer').classList.toggle('hidden'); if (!$('noteComposer').classList.contains('hidden')) $('noteTitle').focus(); };
let noteSearchTimer;
$('noteSearch').addEventListener('input', () => {
  clearTimeout(noteSearchTimer);
  noteSearchTimer = setTimeout(() => { noteQuery = $('noteSearch').value.trim(); loadNotes(); }, 220);
});

$('noteVClose').onclick = $('noteVCloseBtn').onclick = () => $('noteDlg').close();
$('noteVEdit').onclick = () => { if (noteCtx) noteOpenEditor(noteCtx); };
$('noteVDel').onclick = async () => {
  if (!noteCtx || !await ask(t('noteDeleteAsk'))) return;
  await call('deleteNote', { id: noteCtx.id });
  $('noteDlg').close(); await loadNotes();
};
$('noteDlg').addEventListener('close', () => { noteEditId = 0; noteCtx = null; });
$('noteEdCancel').onclick = () => { if (noteCtx) noteOpenView(noteCtx); else $('noteDlg').close(); };
$('noteEdSave').onclick = async () => {
  if (!noteEditId) return;
  await call('updateNote', { id: noteEditId, title: $('noteEdTitle').value.trim() || t('untitledNote'), body: noteRte ? noteRte.get() : '' });
  $('noteDlg').close(); await loadNotes(); toast('noteSaved');
};
$('noteEdDel').onclick = async () => {
  if (!noteEditId || !await ask(t('noteDeleteAsk'))) return;
  await call('deleteNote', { id: noteEditId });
  $('noteDlg').close(); await loadNotes();
};
