// One offline prototype for both the film and the viewer. All edits live in this tab.
(() => {
  const initial = () => ({
    views: [
      {
        name: 'Overview',
        tiles: [
          { id: 'counts', title: 'Job counts' },
          { id: 'machines', title: 'Machines' },
          { id: 'runs', title: 'Runs' },
          { id: 'events', title: 'Events', faults: false },
        ],
      },
    ],
    active: 0,
    menu: false,
    dialog: '',
    draft: null,
    selected: '',
    started: false,
    name: '',
  });
  const selected = (s) => s.draft.tiles.find((tile) => tile.id === s.selected);
  const duplicateName = (s) =>
    !s.name.trim() || s.views.some((v) => v.name.toLowerCase() === s.name.trim().toLowerCase());
  const close = (s) => Object.assign(s, { dialog: '', menu: false, selected: '', draft: null, name: '' });
  function act(s, id, value) {
    switch (id) {
      case 'menu':
        s.menu = !s.menu;
        break;
      case 'duplicate':
        s.menu = false;
        s.dialog = 'new';
        s.name = '';
        break;
      case 'name':
        s.name = value;
        break;
      case 'create':
        if (duplicateName(s)) break;
        s.views.push({ name: s.name.trim(), tiles: structuredClone(s.views[s.active].tiles) });
        s.active = s.views.length - 1;
        close(s);
        break;
      case 'overview':
      case 'release':
      case 'view':
        s.active = id === 'view' ? Number(value) : id === 'overview' ? 0 : 1;
        close(s);
        break;
      case 'edit':
        s.draft = structuredClone(s.views[s.active]);
        s.selected = s.draft.tiles[0].id;
        s.dialog = 'edit';
        break;
      case 'counts':
      case 'runs':
      case 'events':
      case 'machines':
        s.selected = id;
        break;
      case 'faults':
      case 'all':
        selected(s).faults = id === 'faults';
        break;
      case 'wide':
      case 'standard':
        selected(s).wide = id === 'wide';
        break;
      case 'title':
        selected(s).title = value;
        break;
      case 'drop':
      case 'up':
      case 'down': {
        const list = s.draft.tiles,
          from = list.indexOf(selected(s));
        const to = id === 'drop' ? Number(value) : from + (id === 'up' ? -1 : 1);
        if (to >= 0 && to < list.length) list.splice(to, 0, ...list.splice(from, 1));
        break;
      }
      case 'save':
        if (s.draft.tiles.some((t) => !t.title.trim())) break;
        s.views[s.active] = s.draft;
        close(s);
        break;
      case 'advance':
        s.started = true;
        break;
      case 'job':
        s.dialog = 'job';
        s.menu = false;
        break;
      case 'cancel':
        close(s);
        break;
    }
    return s;
  }

  const esc = (txt) =>
    String(txt)
      .replaceAll('&', '&amp;')
      .replaceAll('<', '&lt;')
      .replaceAll('>', '&gt;')
      .replaceAll('"', '&quot;');
  const pos = (x, y, w, h) => 'left:' + x + 'px;top:' + y + 'px;width:' + w + 'px;height:' + h + 'px;';
  const div = (x, y, w, h, body = '', style = '', cls = '', attrs = '') =>
    '<div class="' + cls + '" ' + attrs + ' style="' + pos(x, y, w, h) + style + '">' + body + '</div>';
  const btn = (action, txt, x, y, w, h, cls = '', attrs = '', css = '') =>
    '<button type="button" class="' +
    cls +
    '" ' +
    (action ? 'data-action="' + action + '" ' : '') +
    attrs +
    ' style="' +
    pos(x, y, w, h) +
    css +
    '">' +
    txt +
    '</button>';
  const input = (id, aria, text, x, y, w, limit, hot) =>
    '<input data-action="' +
    id +
    '" aria-label="' +
    aria +
    '" value="' +
    esc(text) +
    '" maxlength="' +
    limit +
    '" style="' +
    pos(x, y, w, 36) +
    (hot ? 'outline:2px solid #f34c22;' : '') +
    '">';
  const text = (x, y, w, body, size = 14, cls = '', style = '') =>
    div(
      x,
      y,
      w,
      size * 1.4,
      esc(body),
      'font-size:' +
        size +
        'px;line-height:1.38;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;' +
        style,
      cls,
    );
  const line = (x, y, w) => div(x, y, w, 1, '', '', 'study__line');
  const photo = (name, x, y, w, h, atX = 0, atY = 0) =>
    div(
      atX,
      atY,
      w,
      h,
      '<img alt="" src="shots/' + name + '.png" style="' + pos(-x, -y, 1280, 900) + '">',
      'overflow:hidden;pointer-events:none',
    );
  const mono = 'study__mono',
    muted = 'study__muted',
    ink = 'study__ink',
    paper = 'study__paper';
  const hit = (id, label, x, y, w, h) =>
    btn(id, '', x, y, w, h, 'study__hit', 'aria-label="' + esc(label) + '"');
  const check = '&#10003;';
  const chevron =
    '<svg viewBox="0 0 16 16" width="16" height="16" style="position:static"><path d="M4 6L8 10L12 6" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"/></svg>';
  const dashboardIcon =
    '<svg viewBox="0 0 16 16" width="16" height="16" style="position:static"><path d="M2 2H14V14H2ZM2 6H14M7 6V14" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linejoin="round"/></svg>';
  function header(s) {
    const current = s.views[s.active];
    let body = photo('home', 0, 0, 1280, 120);
    if (s.started) body += div(863, 75, 98, 28, text(4, 6, 93, '10:15:03 UTC', 12, mono), '', paper);
    body += btn(
      'menu',
      dashboardIcon +
        '<span style="position:static;overflow:hidden;text-overflow:ellipsis;white-space:nowrap">' +
        esc(current.name) +
        '</span>' +
        chevron,
      519,
      73,
      210,
      34,
      '',
      'aria-expanded="' + s.menu + '"',
      'justify-content:space-between;',
    );
    body += hit('edit', 'Edit layout', 991, 73, 116, 34);
    return body;
  }

  function menu(s) {
    let rows = '';
    s.views.forEach((v, i) => {
      rows += btn(
        i < 2 ? ['overview', 'release'][i] : 'view',
        esc(v.name) + (s.active === i ? div(208, 8, 15, 17, check, 'color:#ff653f;') : ''),
        6,
        4 + i * 40,
        239,
        36,
        'study__row' + (s.active === i ? ' study__active' : ''),
        'data-index="' + i + '"',
        'padding-right:26px;overflow:hidden;white-space:nowrap;',
      );
    });
    const y = 4 + 40 * s.views.length;
    rows +=
      line(7, y, 236) + btn('duplicate', '＋ &nbsp; Duplicate dashboard', 6, y + 4, 239, 36, 'study__row');
    return div(519, 111, 253, y + 46, rows, 'z-index:3;', 'study__popup');
  }

  function modal(title, x, y, w, h, body, effect = '') {
    const closeButton = btn(
      'cancel',
      '×',
      w - 49,
      8,
      38,
      35,
      'study__plain',
      'aria-label="Close"',
      'font-size:22px;font-weight:400',
    );
    const frame = text(20, 16, w - 86, title, 16, ink) + closeButton + line(0, 52, w) + body;
    return div(
      0,
      0,
      1280,
      720,
      div(
        x,
        y,
        w,
        h,
        frame,
        '',
        'study__popup',
        'role="dialog" aria-modal="true" aria-label="' + esc(title) + '"',
      ),
      'background:#09080cbf;z-index:5;' + effect,
    );
  }

  function duplicate(s, v) {
    const body =
      text(26, 77, 395, 'Home lab   /   ' + s.views[s.active].name, 13, muted) +
      text(26, 103, 403, 'Dashboard name', 14, ink) +
      input('name', 'Dashboard name', s.name, 26, 132, 404, 26, v.hot === 'name') +
      text(
        26,
        181,
        415,
        s.name.trim() && duplicateName(s)
          ? 'Choose a unique name.'
          : 'Same jobs. Separate layout and filters.',
        13,
        muted,
      ) +
      line(0, 214, 456) +
      btn('cancel', 'Cancel', 215, 227, 80, 36, 'study__plain') +
      btn('create', 'Create copy', 305, 227, 126, 36, 'study__primary', duplicateName(s) ? 'disabled' : '');
    return modal('Duplicate dashboard', 412, 212, 456, 277, body, v.effect);
  }

  // Default coordinates are shared with the filmed cursor. Animate only the affected cards.
  function slots(tiles) {
    let row = 0,
      column = 0;
    return tiles.map((tile) => {
      if (tile.wide && column) {
        row++;
        column = 0;
      }
      const place = { x: 34 + column * 257, y: 194 + row * 108, w: tile.wide ? 505 : 248 };
      if (tile.wide || column) {
        row++;
        column = 0;
      } else column = 1;
      return place;
    });
  }
  const icons = { counts: '⌁', machines: '▣', runs: '◫', events: '∿' };
  function edit(s, v) {
    const list = s.draft.tiles,
      tile = selected(s),
      slot = slots(list);
    const index = list.indexOf(tile);
    const dirty = JSON.stringify(s.draft) !== JSON.stringify(s.views[s.active]);
    let body =
      text(21, 74, 580, 'Home lab   ·   Live   /   ' + s.draft.name, 14, ink) +
      text(21, 103, 710, 'Changes stay in this preview until you save.', 12, muted) +
      line(21, 131, 900) +
      text(21, 148, 290, 'Layout preview', 14, ink) +
      text(468, 148, 71, '4 tiles', 12, muted, 'text-align:right') +
      text(21, 170, 524, 'Drag a tile or use the position controls.', 12, muted) +
      div(20, 185, 534, 358, '', 'border:1px solid #2d2b33;border-radius:12px;', paper);
    for (const [i, t] of list.entries()) {
      let { x, y, w } = slot[i];
      const target = t.id === s.selected;
      let css = '';
      if (v.place) {
        ({ x, y, w, css = '' } = v.place(t, i, { x, y, w }));
      }
      const border = target ? 2 : 1;
      const tag = t.wide ? 'Wide' : 'Standard';
      const face =
        text(11, 11, 30, icons[t.id], 20, '', target ? 'color:#fc4b21' : 'color:#b8b3ad;') +
        text(40, 16, 34, '0' + (i + 1), 12, mono) +
        text(12, 43, w - 26, t.title, 14, ink) +
        text(12, 68, w - 26, tag + (t.faults ? '   ·   Faults' : ''), 12, muted);
      body += div(
        x,
        y,
        w,
        98,
        face +
          hit(t.id, t.title, 0, 0, w - 2 * border, 98 - 2 * border) +
          btn(
            'lift',
            '⠿',
            w - 44,
            4,
            37,
            36,
            'study__grip',
            'data-id="' + t.id + '" aria-label="Move ' + esc(t.title) + '"',
          ),
        css,
        'study__tile' + (target ? ' study__tile--active' : ''),
        'data-slot="' + i + '"',
      );
    }
    const choice = (id, title, x, y, w, on) =>
      btn(
        id,
        title,
        x,
        y,
        w,
        30,
        'study__choice' + (on ? ' study__choice--on' : ''),
        'aria-pressed="' + on + '"',
      );
    let settings =
      text(17, 15, 240, tile.title, 15, ink) +
      text(268, 17, 70, index + 1 + ' of 4', 12, muted, 'text-align:right') +
      text(17, 54, 118, 'Position', 12) +
      btn(
        'up',
        '↑',
        248,
        47,
        38,
        32,
        '',
        'aria-label="Move up"' + (index === 0 ? ' disabled' : ''),
        'font-size:19px',
      ) +
      btn(
        'down',
        '↓',
        296,
        47,
        38,
        32,
        '',
        'aria-label="Move down"' + (index === 3 ? ' disabled' : ''),
        'font-size:19px',
      ) +
      text(17, 88, 184, 'Size', 13) +
      div(17, 107, 321, 36, '', 'border:1px solid #2b2931;border-radius:8px;', paper) +
      choice('standard', 'Standard', 20, 110, 156, !tile.wide) +
      choice('wide', 'Wide', 179, 110, 156, !!tile.wide);
    if (tile.id === 'events') {
      settings +=
        text(17, 159, 211, 'Show', 13) +
        div(17, 178, 321, 36, '', 'border:1px solid #2b2931;border-radius:8px;', paper) +
        choice('all', 'All events', 20, 181, 156, !tile.faults) +
        choice('faults', 'Faults', 179, 181, 156, tile.faults);
    }
    const yy = tile.id === 'events' ? 229 : 159;
    settings +=
      text(17, yy, 168, 'Tile title', 13) +
      input('title', 'Tile title', tile.title, 17, yy + 21, 321, 42, v.hot === 'title') +
      text(17, yy + 67, 301, tile.title.length + ' / 42 characters', 12, muted);
    body +=
      div(568, 145, 355, 398, settings, 'background:#1f1d24;border:1px solid #2b2931;border-radius:9px;') +
      line(0, 552, 944) +
      text(21, 574, 430, dirty ? 'Unsaved changes' : 'No changes', 12, muted) +
      btn('cancel', 'Cancel', 723, 563, 76, 36, 'study__plain') +
      btn(
        'save',
        'Save layout',
        812,
        563,
        111,
        36,
        'study__primary',
        list.some((t) => !t.title.trim()) ? 'disabled' : '',
      );
    return modal('Edit layout', 168, 51, 944, 611, body, v.effect);
  }

  function alert(s, v, w) {
    const primary = w > 700;
    const flash = v.pulse ?? 0;
    const glow =
      'background:linear-gradient(97deg,rgba(243,72,30,' +
      (0.081 + 0.097 * flash) +
      '),#21151a 56%,#161319);border:1px solid #58281c;border-radius:10px;';
    const badge = div(
      w - 207,
      23,
      90,
      36,
      text(0, 8, 90, 'Failed', 14, ink, 'color:#ff6443;text-align:center;'),
      'border-radius:8px;background:#4a1c14;',
    );
    const mark = div(
      21,
      21,
      36,
      36,
      '!',
      'border-radius:50%;border:2px solid #ff5429;color:#ff5429;line-height:31px;font-size:23px;text-align:center;font-weight:610;',
    );
    const arrow = text(w - 93, 20, 20, '›', 27, '', 'line-height:37px;color:#e9ded9');
    const body =
      mark +
      text(76, 13, primary ? 625 : w - 152, '#31   ·   Check deployment target', primary ? 21 : 16, ink) +
      text(
        77,
        45,
        primary ? 670 : w - 155,
        'Acceptance uncertain. Inspect Tutti before retrying.',
        primary ? 15 : 13,
        muted,
        'color:#ded6ce;',
      ) +
      (primary
        ? text(w - 433, 20, 193, '10:13:00 UTC', 14, mono) +
          text(w - 433, 43, 173, 'Pro   ·   MC-24', 13, muted) +
          badge
        : '') +
      arrow;
    return (
      div(
        24,
        57,
        w - 48,
        82,
        body + div(0, 11, 3, 58, '', 'background:#ef4623;border-radius:6px;box-shadow:0 0 14px #f1522685;'),
        glow,
      ) + hit('job', 'Open job #31 · Check deployment target', 24, 57, w - 48, 82)
    );
  }

  function events(s, t, v, w) {
    const wide = w > 700;
    if (!t.faults) {
      return (
        photo('home', 746, 510, 534, 390) + div(0, 0, 351, 56, text(24, 22, 308, t.title, 14, ink), '', paper)
      );
    }
    const header =
      text(24, 18, w - 300, t.title, 17, ink) +
      text(
        w - 310,
        20,
        140,
        s.started ? '2 of 52 events' : '2 of 51 events',
        12,
        muted,
        'text-align:right;',
      ) +
      div(
        w - 147,
        10,
        121,
        35,
        text(12, 9, 28, 'All', 12, muted) +
          div(
            45,
            3,
            71,
            27,
            'Faults',
            'text-align:center;line-height:27px;border-radius:5px;background:#211f27;font-size:13px;',
          ),
        'border:1px solid #302e38;border-radius:7px;',
      );
    return header + alert(s, v, w) + (wide ? '' : photo('faults-live', 746, 682, 534, 84, 0, 155));
  }

  function counts(s, v) {
    let layer = photo('home', 0, 120, 746, 390);
    if (s.started) {
      const progress = v.count ?? 1;
      const flip = (x, from, to, old, newline) => {
        const label = (n, dy) => text(0, dy, 22, n, 23, mono, 'color:#f0ede9;font-weight:500;');
        return (
          div(x, 57, 20, 31, label(from, -34 * progress) + label(to, 34 - 34 * progress), '', paper) +
          div(x - 24, 89, 262, 26, text(0, 4, 240, progress < 0.5 ? old : newline, 12, muted), '', paper)
        );
      };
      layer +=
        flip(48, 2, 3, '2 runs', '2 runs · 1 job') +
        flip(403, 1, 0, '1 queued · 0 blocked', '0 queued · 0 blocked');
      const last = Math.round(36 * progress);
      layer += div(
        685,
        155,
        25,
        127,
        '<svg width="25" height="127" viewBox="0 0 25 127"><path d="M0 63H9V' +
          (63 - last * 0.84) +
          'H25" stroke="#fa461d" fill="none" stroke-width="1.8"/>' +
          '<path d="M0 94H9V' +
          (94 + last * 0.82) +
          'H25" stroke="#ffb40a" stroke-dasharray="4 3" fill="none" stroke-width="1.7"/></svg>',
        'background:#0e0d12;',
      );
      layer += div(92, 316, 211, 30, text(8, 7, 194, 'Through 10:15:03 UTC', 12, mono), '', paper);
    }
    return (
      layer +
      div(
        23,
        57,
        593,
        60,
        '',
        '',
        '',
        'data-queue aria-label="' + (s.started ? '3 active, 0 waiting' : '2 active, 1 waiting') + '"',
      )
    );
  }

  function runs(s, w) {
    let body = photo('home', 0, 510, 746, 390);
    if (s.started) {
      body +=
        div(55, 92, 438, 28, text(2, 3, 418, 'Job · Running · Studio', 12, muted), '', paper) +
        div(
          610,
          70,
          98,
          39,
          text(3, 13, 81, 'Running', 13, '', 'color:#ff5027;text-align:right;'),
          '',
          paper,
        );
    }
    if (w > 746) {
      body +=
        div(605, 1, w - 605, 389, '', 'background:#0e0d12;') + photo('home', 605, 511, 141, 389, w - 141, 1);
      for (const y of [61, 125, 189, 253, 317, 381]) body += line(605, y, w - 746);
      if (s.started)
        body += div(
          w - 136,
          70,
          98,
          39,
          text(3, 13, 81, 'Running', 13, '', 'color:#ff5027;text-align:right;'),
          '',
          paper,
        );
    }
    return body + hit('job', 'Open job #31 · Check deployment target', 0, 254, w, 64);
  }

  function layout(s, v) {
    const tiles = s.views[s.active].tiles;
    const compact = tiles[0].id === 'events' && tiles[0].wide && tiles[0].faults;
    let layer = '',
      x = 0,
      y = 120,
      h = 0;
    for (const [i, t] of tiles.entries()) {
      if (t.wide && x) {
        y += h;
        x = 0;
        h = 0;
      }
      const w = t.wide || (compact && i === 3) ? 1280 : x ? 534 : 746;
      const height = t.id === 'events' && t.faults && t.wide ? 154 : compact && i < 3 ? 315 : 390;
      let content = '';
      switch (t.id) {
        case 'counts':
          content = counts(s, v);
          break;
        case 'machines':
          content = photo('home', 746, 120, 534, 390);
          break;
        case 'events':
          content = events(s, t, v, w);
          break;
        case 'runs':
          content = runs(s, w);
          break;
      }
      if (t.id !== 'events') {
        const original = { counts: 'Job counts', machines: 'Machines', runs: 'Runs' }[t.id];
        if (t.title !== original)
          content += div(0, 0, 382, 56, text(24, 22, 347, t.title, 14, ink), '', paper);
      }
      // The first fault is the interaction target on the compact view.
      if (t.id === 'runs' && compact)
        content = content.replace('data-action="job"', 'data-action="historyJob"');
      layer += div(
        x,
        y,
        w,
        height,
        content,
        'border-bottom:1px solid #29272e;' + (x ? 'border-left:1px solid #29272e;' : ''),
        paper,
        'data-tile="' + t.id + '"',
      );
      h = Math.max(h, height);
      x += w;
      if (x >= 1280) {
        x = 0;
        y += h;
        h = 0;
      }
    }
    return div(0, 0, 1280, y + h, layer, v.layout || '');
  }

  function job(s, v) {
    const body =
      text(27, 86, 519, 'Check deployment target', 28, ink) +
      text(28, 139, 469, 'Deployment check failed', 16, ink, 'color:#ff5d35;') +
      text(28, 181, 514, 'Acceptance uncertain. Inspect Tutti before retrying.', 16) +
      line(28, 233, 501) +
      text(28, 257, 155, 'Reported', 13, muted) +
      text(28, 281, 217, '10:13:00 UTC', 15, mono, 'color:#f6f2ef;') +
      text(277, 257, 204, 'Machine', 13, muted) +
      text(277, 281, 222, 'Pro   ·   MC-24', 15, ink) +
      line(0, 337, 558) +
      btn('cancel', 'Back to dashboard', 368, 351, 166, 36, 'study__primary');
    return modal('Job #31', 361, 157, 558, 402, body, v.effect);
  }

  function markup(s, v = {}) {
    let content = layout(s, v) + header(s);
    if (s.menu) content += menu(s);
    if (s.dialog === 'new') content += duplicate(s, v);
    if (s.dialog === 'edit') content += edit(s, v);
    if (s.dialog === 'job') content += job(s, v);
    return '<div class="study">' + content + '</div>';
  }
  // Repeat the film’s gestures to open the result directly, without a second hardcoded layout.
  function example() {
    const state = initial();
    for (const [action, value] of [
      ['duplicate'],
      ['name', 'Release Watch'],
      ['create'],
      ['edit'],
      ['events'],
      ['faults'],
      ['title', 'Release alerts'],
      ['drop', 0],
      ['wide'],
      ['save'],
      ['advance'],
    ])
      act(state, action, value);
    return state;
  }
  window.MissionStudy = { initial, act, markup, slots };

  const root = document.getElementById('study');
  if (!root) return;
  let s = location.hash === '#release-watch' ? example() : initial(),
    drag = null;
  const advance = document.getElementById('advance');
  window.studyState = () => structuredClone(s);
  function repaint(focus) {
    root.innerHTML = markup(s);
    const sheet = root.querySelector('[role="dialog"]')?.parentNode;
    if (sheet) sheet.style.top = window.scrollY / Number(root.style.zoom || 1) + 'px';
    const selected = root.querySelector('[data-action="' + focus + '"]');
    if (selected) selected.focus({ preventScroll: true });
    advance.disabled = s.started;
    advance.textContent = s.started ? 'Job #34 is running' : 'Start sample job (J)';
  }
  function run(id, value) {
    const back = s.dialog;
    act(s, id === 'historyJob' ? 'job' : id, value);
    let focus = id;
    if (id === 'edit') focus = s.selected;
    if (id === 'duplicate') focus = 'name';
    if (id === 'job' || id === 'historyJob') focus = 'cancel';
    if (['save', 'create', 'release', 'overview', 'view'].includes(id)) {
      window.scrollTo(0, 0);
      focus = 'menu';
    }
    if (id === 'cancel') focus = back === 'edit' ? 'edit' : back === 'job' ? 'job' : 'menu';
    repaint(focus);
  }
  root.addEventListener('input', (e) => {
    const field = e.target.dataset.action;
    if (field !== 'title' && field !== 'name') return;
    const { selectionStart, selectionEnd } = e.target;
    run(field, e.target.value);
    root.querySelector('[data-action="' + field + '"]').setSelectionRange(selectionStart, selectionEnd);
  });
  root.addEventListener('click', (e) => {
    const btn = e.target.closest('button[data-action]');
    if (!btn) {
      if (s.menu) run('cancel');
      return;
    }
    if (s.dialog && !btn.closest('[role=dialog]')) return;
    if (btn.dataset.action === 'lift') return;
    run(btn.dataset.action, btn.dataset.index);
  });
  root.addEventListener('pointerdown', (e) => {
    const grip = e.target.closest('[data-action="lift"]');
    if (!grip) return;
    e.preventDefault();
    const card = grip.parentNode;
    root.setPointerCapture(e.pointerId);
    act(s, grip.dataset.id);
    drag = { card, x: e.clientX, y: e.clientY };
    card.style.pointerEvents = 'none';
    card.style.zIndex = 5;
    card.style.boxShadow = '0 12px 32px #000b';
    card.style.borderColor = '#f34a20';
  });
  root.addEventListener('pointermove', (e) => {
    if (!drag) return;
    const scale = Number(root.style.zoom || 1);
    drag.card.style.transform =
      'translate(' +
      (e.clientX - drag.x) / scale +
      'px,' +
      (e.clientY - drag.y) / scale +
      'px) rotate(-2deg)';
  });
  root.addEventListener('pointerup', (e) => {
    if (!drag) return;
    const dest = document.elementFromPoint(e.clientX, e.clientY)?.closest('[data-slot]');
    drag = null;
    if (dest) run('drop', dest.dataset.slot);
    else repaint(s.selected);
  });
  root.addEventListener('pointercancel', () => {
    if (drag) {
      drag = null;
      repaint(s.selected);
    }
  });
  document.addEventListener('keydown', (e) => {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.key === 'Escape') {
      drag = null;
      run('cancel');
      return;
    }
    if (e.key === 'Enter' && e.target.dataset.action === 'name' && !duplicateName(s)) run('create');
    if (e.target.tagName !== 'INPUT' && e.key.toLowerCase() === 'j' && !s.dialog) run('advance');
    if (e.key === 'Tab' && s.dialog) {
      const controls = Array.from(root.querySelectorAll('[role=dialog] :is(button,input):enabled'));
      if (e.shiftKey && document.activeElement === controls[0]) {
        e.preventDefault();
        controls.at(-1).focus();
      } else if (!e.shiftKey && document.activeElement === controls.at(-1)) {
        e.preventDefault();
        controls[0].focus();
      }
    }
  });
  advance.onclick = () => run('advance');
  document.getElementById('reset').onclick = () => {
    s = initial();
    window.scrollTo(0, 0);
    repaint('menu');
  };
  const fit = document.getElementById('fit');
  let original = false;
  function fitToPage() {
    const constrained = document.documentElement.clientWidth < 1280;
    fit.hidden = !constrained;
    fit.textContent = original ? 'Fit to screen' : 'Actual size';
    root.style.zoom = original ? '1' : String(Math.min(1, document.documentElement.clientWidth / 1280));
    const dialog = root.querySelector('[role="dialog"]')?.parentElement;
    if (dialog) dialog.style.top = window.scrollY / Number(root.style.zoom) + 'px';
  }
  fit.onclick = () => {
    original = !original;
    fitToPage();
  };
  window.addEventListener('resize', fitToPage);
  fitToPage();
  repaint();
})();
