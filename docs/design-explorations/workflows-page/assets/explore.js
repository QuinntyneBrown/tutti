/* explore.js: parts the five designs share. Header, status, start dialog, row menu, toasts and page states.
   No framework and no build step; open any page from disk. */
(function () {
  var params = new URLSearchParams(location.search);
  var state = params.get('state') || 'default';
  var paths = {
    back: '<path d="m12 19-7-7 7-7"/><path d="M19 12H5"/>', plus: '<path d="M12 5v14M5 12h14"/>', clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    search: '<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>', more: '<circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/>',
    play: '<path d="M7 4v16l13-8Z"/>', right: '<path d="m9 6 6 6-6 6"/>', left: '<path d="m15 6-6 6 6 6"/>', pin: '<path d="M12 17v5M9 3h6l-1 7 4 4H6l4-4Z"/>',
    workflow: '<rect x="3" y="3" width="8" height="8" rx="2"/><path d="M7 11v4a2 2 0 0 0 2 2h4"/><rect x="13" y="13" width="8" height="8" rx="2"/>',
    close: '<path d="M6 6l12 12M18 6 6 18"/>',
    Running: '<path d="M21 12a9 9 0 1 1-6-8.5"/>', Queued: '<circle cx="12" cy="12" r="9" stroke-dasharray="3 3"/>', Paused: '<circle cx="12" cy="12" r="9"/><path d="M10 9v6M14 9v6"/>',
    'Needs review': '<circle cx="12" cy="12" r="9"/><path d="M12 7v6M12 16.5v.5"/>', Succeeded: '<circle cx="12" cy="12" r="9"/><path d="m8 12 3 3 5-6"/>',
    'Completed with gaps': '<circle cx="12" cy="12" r="9"/><path d="M8 12h8"/>', Failed: '<circle cx="12" cy="12" r="9"/><path d="m9 9 6 6M15 9l-6 6"/>', Cancelled: '<circle cx="12" cy="12" r="9"/><path d="m6 6 12 12"/>'
  };
  function icon(name) { return '<svg class="icon" aria-hidden="true" viewBox="0 0 24 24">' + paths[name] + '</svg>'; }
  function esc(text) { return String(text).replace(/[&<>"']/g, function (c) { return '&#' + c.charCodeAt(0) + ';'; }); }
  function slug(status) { return status.toLowerCase().replace(/ /g, '-'); }
  function plural(n, word) { return n + ' ' + word + (n === 1 ? '' : 's'); }

  function span(ms) {
    var m = Math.max(1, Math.round(ms / 60000));
    return m < 60 ? m + ' min' : Math.floor(m / 60) + ' h' + (m % 60 ? ' ' + (m % 60) + ' min' : '');
  }
  function days(date) {
    var a = new Date(WF.NOW); a.setHours(0, 0, 0, 0);
    var b = new Date(date); b.setHours(0, 0, 0, 0);
    return Math.round((b - a) / 86400000);
  }
  function clock(date) { return date.toLocaleTimeString('en-CA', { hour: 'numeric', minute: '2-digit' }); }
  function dayName(date) {
    var d = days(date);
    return d === 0 ? 'Today' : d === -1 ? 'Yesterday' : d === 1 ? 'Tomorrow' : date.toLocaleDateString('en-CA', { weekday: 'short', month: 'short', day: 'numeric' });
  }
  /* Relative day in the text, full date in the tooltip and the datetime attribute. */
  function time(date, inSentence) {
    var day = dayName(date);
    if (inSentence && Math.abs(days(date)) < 2) day = day.toLowerCase();
    return '<time datetime="' + date.toISOString() + '" title="' + esc(date.toLocaleString('en-CA', { dateStyle: 'full', timeStyle: 'short' })) + '">' + day + ', ' + clock(date) + '</time>';
  }
  function duration(run) { return span((run.end || WF.NOW) - run.start); }

  /* Shape, colour and words together, so colour is never the only signal. */
  function status(value) { return '<span class="wf-status wf-status--' + slug(value) + '">' + icon(value) + '<span>' + value + '</span></span>'; }
  function progress(run) {
    return '<span class="wf-progress"><span class="wf-progress__track" role="progressbar" aria-label="' + esc(run.workflow.name) + ' progress" aria-valuemin="0" aria-valuemax="' + run.jobs + '" aria-valuenow="' + run.done +
      '"><span class="wf-progress__fill" style="inline-size:' + Math.round(run.done / run.jobs * 100) + '%"></span></span><span class="wf-progress__text">' + run.done + ' of ' + run.jobs + '</span></span>';
  }
  var pages = '../../mocks/pages/';
  function href(run) {
    return pages + ({ P: 'workflow-pauses/default.html', V: 'workflows/tasks-review.html', F: 'workflows/failed.html', R: 'workflows/running.html', Q: 'workflows/running.html' }[run.code] || 'workflows/finished.html');
  }
  /* The one next step a run needs, in words. */
  function nextStep(run) { return { P: 'Decide', V: 'Review tasks', F: 'See failure' }[run.code] || 'Open run'; }
  function startButton(w, small) {
    return '<button class="btn btn--secondary' + (small === false ? '' : ' btn--sm') + '" type="button" data-start="' + w.id + '" aria-label="Start ' + esc(w.name) + '">' + icon('play') + 'Start</button>';
  }
  function menuButton(w) { return '<button class="btn btn--icon btn--sm" type="button" data-menu="' + w.id + '" aria-haspopup="menu" aria-label="More actions for ' + esc(w.name) + '" title="More actions">' + icon('more') + '</button>'; }
  function byId(id) { return WF.workflows.find(function (w) { return w.id === id; }); }

  /* ---- Page frame ---- */
  var designs = [['1-needs-you-first.html', '1 Needs you first'], ['2-tabs-and-table.html', '2 Tabs and table'], ['3-workflow-library.html', '3 Library'], ['4-list-and-detail.html', '4 List and detail'], ['5-timeline.html', '5 Timeline']];
  var here = location.pathname.split('/').pop();
  var lockup = '<svg class="lockup page-layout__lockup" viewBox="0 0 290 76" role="img" aria-label="tutti"><svg x="0" y="2" width="72" height="72" viewBox="0 0 64 64"><circle class="lockup__ring" cx="32" cy="32" r="20"/><circle class="lockup__node" cx="32" cy="12" r="7.5"/><circle class="lockup__node" cx="51.02" cy="25.82" r="7.5"/><circle class="lockup__node" cx="43.76" cy="48.18" r="7.5"/><circle class="lockup__node" cx="20.24" cy="48.18" r="7.5"/><circle class="lockup__node" cx="12.98" cy="25.82" r="7.5"/></svg><svg x="96" y="0" width="194" height="76" viewBox="-4 12 186 76"><g class="lockup__letters"><path d="M10 22 V64 A16 16 0 0 0 26 80"/><path d="M2 40 H26"/><path d="M44 40 V60 A18 18 0 0 0 80 60"/><path d="M80 40 V80"/><path d="M102 22 V64 A16 16 0 0 0 118 80"/><path d="M136 22 V64 A16 16 0 0 0 152 80"/><path d="M94 40 H152"/><path d="M172 40 V80"/></g><circle class="lockup__dot" cx="172" cy="23" r="7"/></svg></svg>';
  var sun = '<svg class="icon theme-toggle__sun" aria-hidden="true" viewBox="0 0 24 24"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M6.3 17.7l-1.4 1.4M19.1 4.9l-1.4 1.4"/></svg><svg class="icon theme-toggle__moon" aria-hidden="true" viewBox="0 0 24 24"><path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z"/></svg>';

  document.body.insertAdjacentHTML('afterbegin',
    '<a class="skip-link" href="#main">Skip to content</a><header class="page-layout__bar"><a class="page-layout__back" href="../../mocks/pages/factory/default.html">' + icon('back') + 'Jobs</a><span class="page-layout__divider" aria-hidden="true"></span>' + lockup +
    '<span class="page-layout__title">Studio</span><div class="page-layout__actions"><button class="btn btn--icon" type="button" data-theme-toggle aria-label="Switch theme">' + sun + '</button></div></header>');
  document.body.insertAdjacentHTML('beforeend',
    '<nav class="mock-bar" aria-label="Mock navigation"><a class="mock-bar__home" href="index.html" aria-label="Compare the designs">⌂</a><ul class="mock-bar__states">' +
    designs.map(function (d) { return '<li><a href="' + d[0] + '"' + (d[0] === here && state === 'default' ? ' aria-current="page"' : '') + '>' + d[1] + '</a></li>'; }).join('') +
    ['empty', 'loading', 'error'].map(function (s) { return '<li><a href="' + here + '?state=' + s + '"' + (s === state ? ' aria-current="page"' : '') + '>' + s + '</a></li>'; }).join('') +
    '</ul><button type="button" data-theme-toggle>Theme</button></nav><div class="toast-region" role="status" aria-live="polite" id="toasts"></div>' +
    '<div class="menu wf-menu" id="row-menu" role="menu" popover></div>' +
    '<dialog class="wf-start" id="start" aria-labelledby="start-title"><div class="wf-start__head"><h2 class="wf-start__title" id="start-title">Find or start a workflow</h2><button class="btn btn--icon btn--sm" type="button" data-close-start aria-label="Close">' + icon('close') + '</button></div>' +
    '<label class="search wf-start__search">' + icon('search') + '<span class="visually-hidden">Search workflows</span><input class="input" id="start-search" type="search" placeholder="Search workflows" autocomplete="off"></label><p class="visually-hidden" role="status" id="start-count"></p><div class="wf-start__list" id="start-list"></div>' +
    '<div class="wf-start__foot"><a class="btn btn--secondary" href="' + pages + 'workflows/file-draft.html">Upload workflow</a><a class="btn btn--secondary" href="' + pages + 'workflows/new.html">Blank workflow</a></div></dialog>');

  /* Title and the page's three actions. One primary; the rarer ones are quieter. */
  function head(ownSchedules) {
    return '<div class="wf-head"><h1 class="wf-head__title">Workflows</h1><div class="wf-head__actions"><button class="btn btn--secondary" type="button" data-open-start>' + icon('search') + 'Find <kbd class="wf-head__key">⌘K</kbd></button>' + (ownSchedules ? '' : '<a class="btn btn--secondary" href="../../mocks/dialogs/schedules/default.html">' + icon('clock') + 'Schedules</a>') + '<button class="btn btn--primary" type="button" data-open-start>' + icon('plus') + 'New workflow</button></div></div>';
  }

  /* Loading, empty and error look the same in every design. True when one was drawn. */
  function pageState(root) {
    if (state === 'loading') root.innerHTML = head() + '<div class="wf-stack" role="status" aria-label="Loading workflows"><span class="skeleton wf-skeleton"></span><span class="skeleton wf-skeleton"></span><span class="skeleton wf-skeleton"></span></div>';
    else if (state === 'error') root.innerHTML = head() + '<div class="alert alert--danger" role="alert"><div class="alert__body"><p class="alert__title">Couldn’t load workflows.</p><div class="alert__actions"><a class="btn btn--secondary btn--sm" href="' + here + '">Try again</a></div></div></div>';
    else if (state === 'empty') root.innerHTML = head() + '<div class="empty"><span class="empty__icon">' + icon('workflow') + '</span><h2 class="empty__title">No workflows yet</h2><p class="empty__text">A workflow runs connected jobs in order. Start from a template, or build your own.</p><div class="empty__actions"><button class="btn btn--primary" type="button" data-open-start>New workflow</button></div></div>';
    else return false;
    return true;
  }
  function noResults(clearLabel) { return '<div class="empty empty--compact"><h3 class="empty__title">Nothing matches</h3><p class="empty__text">Try fewer words or another filter.</p><button class="btn btn--secondary btn--sm" type="button" data-clear>' + (clearLabel || 'Clear filters') + '</button></div>'; }

  function toast(text) {
    var region = document.getElementById('toasts');
    region.innerHTML = '<div class="toast"><div class="toast__body"><p class="toast__title">' + esc(text) + '</p></div></div>';
    clearTimeout(toast.timer);
    toast.timer = setTimeout(function () { region.innerHTML = ''; }, 5000);
  }
  function matches(w, query) {
    var text = (w.name + ' ' + w.project).toLowerCase();
    return query.toLowerCase().split(/\s+/).every(function (word) { return text.includes(word); });
  }

  /* ---- Start dialog ---- */
  var start = document.getElementById('start'), startSearch = document.getElementById('start-search');
  function drawStart() {
    var query = startSearch.value.trim();
    var found = state === 'empty' ? [] : WF.workflows.filter(function (w) { return matches(w, query); });
    var pinned = query ? [] : found.filter(function (w) { return w.pinned; });
    function row(w) { return '<button class="wf-start__item" type="button" data-start="' + w.id + '"><span class="wf-start__name">' + esc(w.name) + '</span><span class="wf-start__meta">' + esc(w.project) + ' · ' + plural(w.jobs, 'job') + '</span></button>'; }
    function group(title, items) { return items.length ? '<h3 class="wf-start__group">' + title + '</h3>' + items.map(row).join('') : ''; }
    var recent = found.filter(function (w) { return pinned.indexOf(w) < 0; }).sort(function (a, b) { return (b.last ? b.last.start : 0) - (a.last ? a.last.start : 0); });
    document.getElementById('start-list').innerHTML = found.length ? group('Pinned', pinned) + group(query ? 'Matches' : 'Latest first', recent) : '<p class="wf-start__none">No workflow matches. Start with a blank one or upload a file.</p>';
    document.getElementById('start-count').textContent = plural(found.length, 'workflow');
  }
  function openStart() { startSearch.value = ''; drawStart(); start.showModal(); startSearch.focus(); }
  startSearch.addEventListener('input', drawStart);
  start.addEventListener('keydown', function (e) {
    if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return;
    var items = [startSearch].concat([].slice.call(start.querySelectorAll('.wf-start__item')));
    var next = items[items.indexOf(document.activeElement) + (e.key === 'ArrowDown' ? 1 : -1)];
    if (next) { e.preventDefault(); next.focus(); }
  });

  /* ---- Row menu: the rare and the destructive actions, out of the rows ---- */
  var menu = document.getElementById('row-menu'), menuOwner;
  function openMenu(button) {
    var w = byId(button.dataset.menu);
    menuOwner = button;
    menu.innerHTML = ['Edit workflow', 'Schedule…', 'Download'].map(function (t) { return '<button class="menu__item" type="button" role="menuitem" data-say="' + t + '">' + t + '</button>'; }).join('') +
      '<div class="menu__divider" role="separator"></div><button class="menu__item menu__item--danger" type="button" role="menuitem" data-say="Asks before deleting ' + esc(w.name) + '">Delete workflow…</button>';
    menu.showPopover();
    var box = button.getBoundingClientRect();
    menu.style.left = Math.max(8, Math.min(innerWidth - menu.offsetWidth - 8, box.right - menu.offsetWidth)) + 'px';
    menu.style.top = (box.bottom + menu.offsetHeight + 8 > innerHeight ? box.top - menu.offsetHeight - 4 : box.bottom + 4) + 'px';
    menu.querySelector('button').focus();
  }
  menu.addEventListener('keydown', function (e) {
    var items = [].slice.call(menu.querySelectorAll('[role=menuitem]')), i = items.indexOf(document.activeElement);
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); items[(i + (e.key === 'ArrowDown' ? 1 : items.length - 1)) % items.length].focus(); }
    if (e.key === 'Escape' || e.key === 'Tab') { menu.hidePopover(); if (menuOwner) menuOwner.focus(); }
  });

  document.addEventListener('click', function (e) {
    var hit = function (selector) { return e.target.closest(selector); };
    if (hit('[data-open-start]')) openStart();
    else if (hit('[data-close-start]') || e.target === start) start.close();
    else if (hit('[data-menu]')) openMenu(hit('[data-menu]'));
    else if (hit('[data-start]')) { if (start.open) start.close(); toast('Opens ' + byId(hit('[data-start]').dataset.start).name + ' to check and run'); }
    else if (hit('[data-say]')) { if (menu.matches(':popover-open')) { menu.hidePopover(); menuOwner.focus(); } toast(hit('[data-say]').dataset.say); }
  });
  document.addEventListener('keydown', function (e) {
    if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); if (!start.open) openStart(); }
  });

  /* Filters live in the address, so Back, reload and shared links keep them. */
  function remember(values) {
    var url = new URL(location.href);
    Object.keys(values).forEach(function (k) { if (values[k]) url.searchParams.set(k, values[k]); else url.searchParams.delete(k); });
    try { history.replaceState(null, '', url); } catch (err) { /* opened from disk in a strict browser */ }
  }

  window.UI = { params: params, icon: icon, esc: esc, plural: plural, span: span, days: days, clock: clock, dayName: dayName, time: time, duration: duration, status: status, slug: slug, progress: progress, href: href,
    nextStep: nextStep, startButton: startButton, menuButton: menuButton, byId: byId, head: head, pageState: pageState, noResults: noResults, toast: toast, matches: matches, remember: remember };
})();
