// Throwaway mockup. Nothing here touches the game, Steam or any file.
const $ = s => document.querySelector(s);
const esc = s => String(s).replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const clean = n => n.replace(/^[\s!~']+/, '').replace(/^\[(REP|Rep|RGON|BETA|REP\(\+\))\]\s*/, '');
const ascii = (a, b) => a.n < b.n ? -1 : a.n > b.n ? 1 : 0;
const IPECAC = '1925867065', POG = '2490515687';
const broken = {
  [IPECAC]: {state:'Did not load', sure:'Certain', plain:'IPECAC stopped while starting, so none of its items were in your last run.',
    log:'ipecac_1925867065/classy.lua:12: assertion failed!'},
  [POG]: {state:'Loaded, then kept failing', sure:'Certain', plain:'It threw about 1,700 errors during your last run. The mod was on, but its reactions probably did nothing.',
    log:"pogforgooditems_2490515687/main.lua:540: bad argument #1 to 'pairs' (table expected, got nil)"}
};
const mods = window.MODS.map(m => ({...m, show: clean(m.n), rg: m.rg && !['836319872','3134600246'].includes(m.id)}));
const S = {page:'mods', q:'', filter:'all', sel:IPECAC, profile:'Main run', ignored:new Set(), order:mods.filter(m => m.on).sort(ascii), moved:new Set(), crash:null, rules:'', shopq:''};
const byId = id => mods.find(m => m.id === id);
const problems = () => Object.keys(broken).filter(id => byId(id)?.on && !S.ignored.has(id));

const I = { // original line icons
  mods:'<path d="M4 5h16v14H4zM4 10h16M9 5v14"/>',
  order:'<path d="M5 6h9M5 12h12M5 18h6M19 5v13m-3-3 3 4 3-4"/>',
  workshop:'<path d="M4 10 6 4h12l2 6M5 10v10h14V10M9 20v-6h6v6M4 10h16"/>',
  diagnose:'<path d="M12 3c-5 0-8 3-8 7 0 3 1 4 3 5v5h10v-5c2-1 3-2 3-5 0-4-3-7-8-7zM8 10v2M16 10v2M10 20v-3M14 20v-3"/>',
  changed:'<path d="M12 4a8 8 0 1 1-7 4M5 3v5h5M12 8v5l3 2"/>',
  conflicts:'<path d="m4 4 13 13M20 4 7 17M3 15l6 6M21 15l-6 6"/>',
  backups:'<path d="M4 9c0-4 16-4 16 0v11H4zM4 12h16M10 12v4h4v-4"/>',
  repentogon:'<path d="M12 3v18M6 8h12M8 21h8"/>'
};
const icon = k => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${I[k]}</svg>`;
const PAGES = [['mods','Mods'],['order','Load order'],['workshop','Workshop'],['diagnose','Diagnose'],['changed','What changed'],['conflicts','Conflicts'],['backups','Backups'],['repentogon','REPENTOGON']];
const thumb = m => m.th ? `<img class="thumb" src="thumbs/${esc(m.th)}" alt="">` : `<span class="thumb" aria-hidden="true">${esc((m.show.match(/[a-z0-9]/i) || ['?'])[0].toUpperCase())}</span>`;
const top_ = (h, p, acts = '') => `<div class="top"><h1>${h}</h1><p>${p}</p><div class="acts">${acts}</div></div>`;
const btn = (label, act, cls = '', arg = '') => `<button class="btn ${cls}" data-act="${act}" data-arg="${esc(arg)}">${label}</button>`;

function modList() {
  const q = S.q.toLowerCase();
  const l = mods.filter(m => (m.n + ' ' + m.t.join(' ')).toLowerCase().includes(q) &&
    (S.filter === 'all' || S.filter === 'on' && m.on || S.filter === 'off' && !m.on || S.filter === 'rg' && m.rg || S.filter === 'bad' && problems().includes(m.id)))
    .sort((a, b) => a.show.localeCompare(b.show));
  if (!l.length) return `<div class="empty"><h2>No mods match</h2><p>Try another word, or clear the search.</p>${btn('Clear search', 'clear')}</div>`;
  return l.map(m => `<div class="row ${m.on ? '' : 'off'} ${S.sel === m.id ? 'sel' : ''}">
    <button class="heart" role="switch" aria-checked="${m.on}" aria-label="${esc(m.show)}" title="${m.on ? 'On' : 'Off'}" data-act="toggle" data-arg="${m.id}"><svg viewBox="0 0 30 28"><path d="M15 26C8 20 2 15 2 9c0-7 10-9 13-2 3-7 13-5 13 2 0 6-6 11-13 17z"/><path class="shine" d="M7 10c0-2 1-3 3-3"/></svg></button>
    ${thumb(m)}
    <button class="pick" data-act="select" data-arg="${m.id}"><b>${esc(m.show)}</b><small>${m.on ? 'On' : 'Off'}, version ${esc(m.v)}</small></button>
    <span>${problems().includes(m.id) ? '<span class="tag bad">Broken</span>' : m.rg ? '<span class="tag rg">Needs REPENTOGON</span>' : ''}</span></div>`).join('');
}
function detail() {
  const m = byId(S.sel); if (!m) return '';
  const b = problems().includes(m.id) && broken[m.id];
  return `${thumb(m)}<h2>${esc(m.show)}</h2>
    ${b ? `<p><span class="tag bad">${b.state}</span></p><p>${b.plain}</p>` : `<p>${esc(m.d || 'No description in this mod.')}</p>`}
    <dl><dt>Version</dt><dd>${esc(m.v)}</dd><dt>Type</dt><dd>${m.lua ? 'Runs code' : 'Art or sound only'}</dd><dt>Needs</dt><dd>${m.rg ? 'REPENTOGON' : 'Nothing listed'}</dd></dl>
    <div class="stack">${b ? btn('See what went wrong', 'go', 'red', 'diagnose') : ''}${btn(m.on ? 'Turn off' : 'Turn on', 'toggle', '', m.id)}${btn('Open in Steam Workshop', 'say', '', 'Would open this mod in Steam')}</div>`;
}
const V = {
  mods() {
    const on = mods.filter(m => m.on).length, p = problems().length;
    return top_('Mods', `${on} of ${mods.length} are on.`, `<label>Profile <select class="field" id="profile">${['Main run','Dead God hunt','Vanilla plus','Co-op night'].map(x => `<option ${x === S.profile ? 'selected' : ''}>${x}</option>`).join('')}</select></label>${btn('Save as new', 'say', '', 'Would save these mods as a new profile')}`) +
      (p ? `<div class="alert"><p><b>${p} ${p === 1 ? 'mod' : 'mods'} broke in your last run.</b> Nothing has been turned off.</p>${btn('Show me', 'go', '', 'diagnose')}</div>` : '') +
      `<div class="acts"><input class="field" id="q" type="search" placeholder="Search names or tags" aria-label="Search mods" value="${esc(S.q)}"><div class="chips">${[['all','All'],['on','On'],['off','Off'],['bad','Broken'],['rg','Needs REPENTOGON']].map(([k, l]) => `<button class="chip" aria-pressed="${S.filter === k}" data-act="filter" data-arg="${k}">${l}</button>`).join('')}</div></div>
      <div class="split"><div class="list scroll" id="list">${modList()}</div><aside class="note" id="detail" aria-label="Selected mod">${detail()}</aside></div>`;
  },
  order() {
    const why = m => S.moved.has(m.id) ? ['You moved it here', 'Your rule'] : /Stage API|Config Menu|ReactionAPI|Items API/.test(m.n) ? ['Other mods build on this, so it loads early', 'Shared rule'] : /Encyclopedia|miniMAPI|item descriptions/.test(m.n) ? ['Its author named it to load near the top', 'Mod author'] : ['No rule, sorted by name', ''];
    return top_('Load order', 'Isaac loads from top to bottom. Drag a mod, or use the arrows.', `${btn('Sort for me', 'autosort')}${btn(S.moved.size ? `Review ${S.moved.size} ${S.moved.size === 1 ? 'move' : 'moves'}` : 'Review moves', 'preview', 'main')}`) +
      `<div class="list scroll" id="ordlist">${S.order.map((m, i) => { const [w, r] = why(m); return `<div class="ord ${S.moved.has(m.id) ? 'moved' : ''}" draggable="true" data-i="${i}"><span class="num">${i + 1}</span>${thumb(m)}<b>${esc(m.show)}</b><span class="why">${w}${r ? ` <span class="tag dim">${r}</span>` : ''}</span><span><button class="mv" aria-label="Move ${esc(m.show)} up" data-act="up" data-arg="${i}" ${i ? '' : 'disabled'}>▲</button><button class="mv" aria-label="Move ${esc(m.show)} down" data-act="down" data-arg="${i}" ${i < S.order.length - 1 ? '' : 'disabled'}>▼</button></span></div>`; }).join('')}</div>
      <div class="acts">${btn('Import a list', 'say', '', 'Would open an order shared by someone else')}${btn('Export mine', 'say', '', 'Would save your order as a file to share')}${btn('Update shared rules', 'say', '', 'Would download the latest rules from GitHub')}</div>`;
  },
  workshop() {
    const l = mods.filter(m => m.th && m.n.toLowerCase().includes(S.shopq.toLowerCase())).slice(0, 18);
    return top_('Workshop', 'Search Steam and add mods without leaving this window.', btn('Open Steam Workshop', 'say', '', 'Would open the Isaac Workshop in Steam')) +
      `<div class="acts"><input class="field" id="shopq" type="search" aria-label="Search the Workshop" placeholder="Search the Workshop" value="${esc(S.shopq)}"><select class="field" aria-label="Sort by"><option>Most popular</option><option>Newest</option><option>Recently updated</option></select></div>
      <div class="scroll"><div class="shop" id="shop">${l.map(m => `<div>${thumb(m)}<b>${esc(m.show)}</b><div class="acts">${btn(m.sub === false ? 'Subscribe' : 'Unsubscribe', 'sub', m.sub === false ? 'main' : '', m.id)}</div></div>`).join('') || '<p>No results in this example.</p>'}</div></div>`;
  },
  diagnose() {
    const p = problems(), c = S.crash;
    const cases = p.map(id => { const m = byId(id), b = broken[id]; return `<article class="case">${thumb(m)}<div><h2>${esc(m.show)}</h2><p><b>${b.state}.</b> ${b.plain}</p><p>Possible cause: REPENTOGON changed to 2.0.0 today, and this mod may not support it yet. That link is a guess. The error itself is from your log.</p><details><summary>Show the log line</summary><code>${esc(b.log)}</code></details></div><div class="stack">${btn('Turn off', 'disable', 'red', id)}${btn('Reinstall', 'say', '', 'Would download a clean copy from Steam')}${btn('Ignore', 'ignore', 'quiet', id)}</div></article>`; }).join('');
    const n = S.order.length;
    const finder = !c ? `<p>Use this when Isaac crashes and the log doesn't say why. It turns off half your mods, you play, and you say if it still broke. With ${n} mods on, it takes about ${Math.ceil(Math.log2(n))} rounds. Your setup comes back when you finish or stop.</p><p>${btn('Start crash finder', 'crash', 'main')}</p>`
      : c.hi - c.lo <= 1 ? `<h2>${esc(S.order[c.lo].show)}</h2><p>This is the mod left after ${c.round - 1} rounds. Play once with only this mod off to confirm it.</p><div class="acts">${btn('Turn it off', 'crashdone', 'red', S.order[c.lo].id)}${btn('Put everything back', 'crashstop')}</div>`
      : `<h2>Round ${c.round}</h2><p>${c.mid - c.lo} suspects are on. Start Isaac and try to make it break.</p><div class="halves" aria-hidden="true">${S.order.map((_, i) => `<i class="${i < c.lo || i >= c.hi ? 'clear' : i < c.mid ? 'in' : ''}"></i>`).join('')}</div><div class="acts">${btn('It still broke', 'half', 'red', 'bad')}${btn('It worked', 'half', 'main', 'good')}${btn('Stop and put everything back', 'crashstop', 'quiet')}</div>`;
    return top_('Diagnose', p.length ? `Your last run, today at 13:48. ${p.length} ${p.length === 1 ? 'mod needs' : 'mods need'} a decision.` : 'Your last run, today at 13:48.', btn('Copy a report', 'say', '', 'Would copy a short report without your name or folders')) +
      `<div class="scroll">${cases || '<div class="empty"><h2>Nothing left to fix</h2><p>Play again and this page will check the new log.</p></div>'}<section style="padding:20px 4px"><h2>Crash finder</h2><div style="max-width:68ch" id="finder">${finder}</div></section></div>`;
  },
  changed() {
    return top_('What changed', 'Compared with 30 October 2025, the setup you marked as working.', btn('Mark today as working', 'say', 'main', 'Would save today as the setup to compare with')) +
      `<div class="scroll"><ul class="rows">
      <li><div><b>REPENTOGON changed to 2.0.0</b><small>Its whole mod API was rewritten, so this is the first thing to suspect.</small></div><span class="tag bad">Likely to break mods</span></li>
      <li><div><b>Isaac updated to a new build</b><small>Today at 13:40</small></div><span class="tag dim">Check</span></li>
      <li><div><b>Repentance changed to Repentance+</b><small>You now use a different save folder.</small></div><span class="tag dim">Check</span></li>
      <li><div><b>DeadGod Helper: Reworked</b><small>New since then</small></div><span class="tag ok">Added</span></li>
      <li><div><b>Every Item Stacks!</b><small>New since then</small></div><span class="tag ok">Added</span></li>
      <li><div><b>Reroll Until Good Item</b><small>New since then</small></div><span class="tag ok">Added</span></li></ul></div>`;
  },
  conflicts() {
    const c = [['Main menu title','Psychosis, The Glaze Ceremony and IPECAC all replace it','The Glaze Ceremony'],['Player death animation',"Garry's Mod Death Animation and pog for good pills","pog for good pills"],['Pog costumes, 6 colours','POG for Good Items and Reaction_port_pack','Reaction_port_pack'],['Repentance+ logo','Epiphany and Repentance Plus!','Epiphany']];
    return top_('Conflicts', 'These mods replace the same file. Only one version can show in the game.', btn('Change the order', 'go', '', 'order')) +
      `<div class="scroll"><ul class="rows">${c.map(([a, b, w]) => `<li><div><b>${a}</b><small>${b}</small></div><div><span class="winner">${w} would win</span></div></li>`).join('')}</ul><details style="padding:14px 2px"><summary>Shared menu files used by 8 mods</summary><p style="max-width:68ch">These mods ship copies of the same in-game menu. That is normal and usually harmless, so they stay hidden here.</p></details></div>`;
  },
  backups() {
    const r = (a, b) => `<li><div><b>${a}</b><small>${b}</small></div>${btn('Restore', 'restore', '', a)}</li>`;
    return top_('Backups', 'A copy is made before every change this app writes.', btn('Back up now', 'say', 'main', 'Would back up saves, mod names and profiles')) +
      `<div class="scroll two"><section><h2>Isaac saves</h2><ul class="rows">${r('Save slot 1', 'Today, 13:50')}${r('Save slot 1', '19 January 2025, 16:18')}${r('Save slot 2', '19 January 2025, 16:18')}</ul><p style="margin-top:12px">Steam Cloud can put the newer save back. You'll be told how to avoid that before restoring.</p></section><section><h2>Mods and order</h2><ul class="rows">${r('Original mod names', 'All 80 mods, as their authors named them')}${r('Before the last sort', 'Today, 13:30')}${r('Main run profile', 'Yesterday, 21:12')}</ul></section></div>`;
  },
  repentogon() {
    const rg = mods.filter(m => m.rg);
    return top_('REPENTOGON', 'The script extender some mods need to work.', btn('Repair', 'say', '', 'Would hand over to the official launcher to repair it')) +
      `<div class="scroll two"><section><h2>Version 2.0.0 is installed</h2><p style="margin:8px 0">Released today. Mods made for 1.x may break until their authors update them.</p><ul class="rows"><li><div><b>Get unstable versions</b><small>This is on now. Turn it off to wait for tested releases.</small></div>${btn('Turn off', 'say', '', 'Would change this in the official launcher')}</li><li><div><b>Official launcher</b><small>Found. It does the installing and patching.</small></div>${btn('Open', 'say', '', 'Would open the REPENTOGON launcher')}</li></ul></section>
      <section><h2>Mods that need it</h2><ul class="rows">${rg.map(m => `<li><div><b>${esc(m.show)}</b></div><span class="tag ${m.on ? 'ok' : 'dim'}">${m.on ? 'On' : 'Off'}</span></li>`).join('')}</ul></section></div>`;
  }
};

function rooms() {
  const p = problems().length;
  $('#rooms').innerHTML = PAGES.map(([k, l]) => `<button class="room" data-act="go" data-arg="${k}" ${S.page === k ? 'aria-current="page"' : ''} aria-label="${l}${k === 'diagnose' && p ? `, ${p} problems` : ''}"><span class="cell">${icon(k)}${k === 'diagnose' && p ? `<span class="count">${p}</span>` : ''}</span><b>${l}</b></button>`).join('');
}
function draw(sel) { // keep scroll position when redrawing the same page
  const old = document.querySelector('#page .scroll'), y = old ? old.scrollTop : 0;
  $('#page').innerHTML = V[S.page](); rooms();
  const now = document.querySelector('#page .scroll'); if (now) now.scrollTop = y;
  if (sel) document.querySelector(sel)?.focus();
}
let undo = null, timer;
function toast(t, u) {
  undo = u; clearTimeout(timer);
  $('#toast').innerHTML = `<div><span>${esc(t)}</span>${u ? '<button data-act="undo">Undo</button>' : ''}</div>`;
  timer = setTimeout(() => $('#toast').innerHTML = '', 6000);
}
function setOn(id, on) { const m = byId(id); m.on = on; S.order = on ? (S.order.includes(m) ? S.order : [...S.order, m].sort(ascii)) : S.order.filter(x => x !== m); S.crash = null; }
function move(a, b) { if (b < 0 || b >= S.order.length || a === b) return; const [m] = S.order.splice(a, 1); S.order.splice(b, 0, m); S.moved.add(m.id); S.crash = null; }
const nextHalf = c => c.mid = Math.ceil((c.lo + c.hi) / 2);
const A = {
  go(k) { $('#toast').innerHTML = ''; S.page = k; draw(); document.querySelector('#page .scroll')?.scrollTo(0, 0); const s = $('#sheet'); s.classList.remove('enter'); void s.offsetWidth; s.classList.add('enter'); s.focus({preventScroll:true}); },
  toggle(id, el) { const m = byId(id), on = !m.on; setOn(id, on); draw(el.classList.contains('heart') ? `.heart[data-arg="${id}"]` : null); toast(`${m.show} is ${on ? 'on' : 'off'}`, () => setOn(id, !on)); },
  select(id) { S.sel = id; draw(`.pick[data-arg="${id}"]`); },
  filter(k) { S.filter = k; draw(`.chip[data-arg="${k}"]`); },
  clear() { S.q = ''; S.filter = 'all'; draw('#q'); },
  say(t) { toast(t); },
  play() { const v = $('#mode').value === 'vanilla', n = mods.filter(m => m.on && m.rg).length; toast(v && n ? `Would start vanilla. ${n} mods that need REPENTOGON won't work` : `Would start Isaac with ${v ? 'vanilla' : 'REPENTOGON'}`); },
  disable(id) { setOn(id, false); draw(); toast(`${byId(id).show} is off`, () => setOn(id, true)); },
  ignore(id) { S.ignored.add(id); draw(); toast(`Ignored ${byId(id).show} for this run`, () => S.ignored.delete(id)); },
  up(i) { move(+i, +i - 1); draw(`[data-act=up][data-arg="${Math.max(1, i - 1)}"]`); },
  down(i) { move(+i, +i + 1); draw(`[data-act=down][data-arg="${Math.min(S.order.length - 2, +i + 1)}"]`); },
  autosort() { const before = [...S.order], was = new Set(S.moved); const i = S.order.findIndex(m => /Items API/.test(m.n)); if (i > 3) move(i, 3); draw(); toast('Moved Unique Items API above the mods that use it', () => { S.order = before; S.moved = was; }); },
  preview() {
    const ids = [...S.moved].map(byId).filter(m => m.on), d = $('#dlg');
    d.innerHTML = ids.length ? `<h2>Rename these mods?</h2><p>Isaac orders mods by name, so every mod gets a number in front. You'll see the numbers in the game's own mod menu. The original names are backed up first.</p><ul class="diff">${S.order.map(m => `<li><del>${esc(m.n)}</del><ins>${String(S.order.indexOf(m) + 1).padStart(3, '0')} ${esc(m.show)}</ins></li>`).join('')}</ul><p>You moved ${ids.length}. Mods that are off get numbers too, so turning one on later keeps its place.</p><div class="acts">${btn('Cancel', 'close')}${btn('Rename mods', 'apply', 'main')}</div>` : `<h2>Nothing to review</h2><p>Move a mod or use "Sort for me" first.</p><div class="acts">${btn('Close', 'close', 'main')}</div>`;
    d.showModal();
  },
  close() { $('#dlg').close(); },
  apply() { $('#dlg').close(); S.moved.clear(); draw(); toast('Renamed. The original names are in Backups'); },
  sub(id) { const m = byId(id); m.sub = m.sub === false; draw(`[data-act=sub][data-arg="${id}"]`); toast(`Would ${m.sub ? 'subscribe to' : 'unsubscribe from'} ${m.show}`); },
  restore(n) { const d = $('#dlg'); d.innerHTML = `<h2>Restore ${esc(n)}?</h2><p>This replaces what you have now. Your current version is backed up first, so you can go back.</p><div class="acts">${btn('Cancel', 'close')}${btn('Restore', 'restored', 'main', n)}</div>`; d.showModal(); },
  restored(n) { $('#dlg').close(); toast(`Would restore ${n}`); },
  crash() { S.crash = {lo:0, hi:S.order.length, round:1}; nextHalf(S.crash); draw(); $('#finder').scrollIntoView({block:'center'}); },
  half(r) { const c = S.crash; if (r === 'bad') c.hi = c.mid; else c.lo = c.mid; c.round++; nextHalf(c); draw(); },
  crashstop() { S.crash = null; draw(); toast('Your mods are back as they were'); },
  crashdone(id) { S.crash = null; A.disable(id); },
  undo() { undo?.(); undo = null; draw(); $('#toast').innerHTML = ''; }
};
document.addEventListener('click', e => { const b = e.target.closest('[data-act]'); if (b) A[b.dataset.act](b.dataset.arg, b); });
document.addEventListener('input', e => {
  if (e.target.id === 'q') { S.q = e.target.value; $('#list').innerHTML = modList(); }
  if (e.target.id === 'shopq') { S.shopq = e.target.value; const at = e.target.selectionStart; draw('#shopq'); $('#shopq').setSelectionRange(at, at); }
  if (e.target.id === 'profile') { S.profile = e.target.value; toast(`Would switch to ${S.profile}`); }
});
let from = null;
document.addEventListener('dragstart', e => { const r = e.target.closest?.('.ord'); if (r) { from = +r.dataset.i; e.dataTransfer.effectAllowed = 'move'; } });
document.addEventListener('dragover', e => { const r = e.target.closest?.('.ord'); if (r && from !== null) { e.preventDefault(); document.querySelectorAll('.over').forEach(x => x.classList.remove('over')); r.classList.add('over'); } });
document.addEventListener('drop', e => { const r = e.target.closest?.('.ord'); if (r && from !== null) { e.preventDefault(); move(from, +r.dataset.i); from = null; draw(); } });
document.addEventListener('dragend', () => { from = null; document.querySelectorAll('.over').forEach(x => x.classList.remove('over')); });
draw();
