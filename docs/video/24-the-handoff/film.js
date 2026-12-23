import { workflowCuts, practice, actions, finalSwipe } from './edit.js';

// The edit is deterministic at any frame. Camera positions use the source screens' CSS pixels.
const timing = window.FILM_TIMING;
const beat = timing.beat,
  bar = timing.bar;
const stage = document.getElementById('stage');
const query = new URLSearchParams(location.search);
const full = query.has('masters');
const source = '../.cache/24-the-handoff/plates/';
let answers;
let marks = {};
const clamp = (x) => Math.min(1, Math.max(0, x));
const lerp = (a, b, p) => a + (b - a) * p;
const linear = (t, a, b) => clamp((t - a) / (b - a));
const ease = (x) => x * x * x * (10 + x * (-15 + 6 * x));
const ramp = (t, a, b) => ease(linear(t, a, b));
const pop = (t, a, b) => 1 - (1 - linear(t, a, b)) ** 4;
const xy = (x, y) => 'translate3d(' + x + 'px,' + y + 'px,0)';
const box = (c, x, y, w, h, content = '', css = '') =>
  '<div class="' +
  c +
  '" style="left:' +
  x +
  'px;top:' +
  y +
  'px;width:' +
  w +
  'px;height:' +
  h +
  'px;' +
  css +
  '">' +
  content +
  '</div>';
const cover = (c, content = '', css = '') => box(c, 0, 0, 1920, 1080, content, css);
const fade = (p, x = 0, y = 0) => 'opacity:' + clamp(p) + ';transform:' + xy(x, y) + ';';
const label = (value, x, y, w, size, c = '', css = '') =>
  box(c, x, y, w, size * 1.3, value, 'font-size:' + size + 'px;' + css);
const image = (name, x, y, w, css = '') =>
  '<img style="left:' + x + 'px;top:' + y + 'px;width:' + w + 'px;' + css + '" src="shots/' + name + '.png">';
const bg = () => cover('scene') + cover('dotfield');
const focus = (name, w, cx, cy, z, css = '') => image(name, 960 - cx * z, 540 - cy * z, w * z, css);
const crop = (name, width, left, top, w, h, scale, css = '') =>
  box(
    '',
    0,
    0,
    w * scale,
    h * scale,
    image(name, -left * scale, -top * scale, width * scale),
    'overflow:hidden;' + css,
  );

function brand(x, y, w, css = '') {
  let mark = '<circle cx="32" cy="32" r="20" fill="none" stroke="currentColor" stroke-width="5"/>';
  for (let i = 0; i < 5; i++) {
    const a = (i * 0.4 - 0.5) * Math.PI;
    mark +=
      '<circle cx="' +
      (32 + 20 * Math.cos(a)) +
      '" cy="' +
      (32 + 20 * Math.sin(a)) +
      '" r="7.5" fill="#f34222" stroke="#131218" stroke-width="3"/>';
  }
  return box(
    'brand',
    x,
    y,
    w,
    (w * 76) / 290,
    '<svg viewBox="0 0 290 76" width="100%" height="100%"><svg y="2" width="72" height="72" viewBox="0 0 64 64">' +
      mark +
      '</svg><svg x="96" width="194" height="76" viewBox="-4 12 186 76"><path fill="none" stroke="currentColor" stroke-width="10" stroke-linecap="round" d="M10 22V64 A16 16 0 0 0 26 80 M2 40H26 M44 40V60 A18 18 0 0 0 80 60 M80 40V80 M102 22V64 A16 16 0 0 0 118 80 M136 22V64 A16 16 0 0 0 152 80 M94 40H152 M172 40V80"/><circle cx="172" cy="23" r="7" fill="#ff4523"/></svg></svg>',
    css,
  );
}

function plate(name, frame) {
  const n = String(Math.max(0, frame)).padStart(4, '0');
  const url = full ? source + name + '/' + n + '.png' : 'stills/' + name + '.jpg';
  return '<img width="1920" height="1080" src="' + url + '">';
}

// A bevelled strip passes the lens between the two parts of a cut. The entire stage is covered at midpoint.
function swipe(t, mid, width = 0.61, dir = 1) {
  const p = linear(t, mid - width / 2, mid + width / 2);
  if (!p || p === 1) return '';
  const left = lerp(-2820, 2370, p) * dir + (dir < 0 ? -449 : 0);
  const band = (x, w, color) => box('', x, 0, w, 1360, '', 'background:' + color);
  return box(
    '',
    left,
    -140,
    2370,
    1360,
    band(0, 2370, 'linear-gradient(99deg,#1a191e 0%,#110f15 66%,#383237 94%,#0d0c11)') +
      band(110, 24, 'linear-gradient(90deg,#f65917,#ffb888,#d22108)') +
      band(1760, 516, 'linear-gradient(90deg,#7b1e0b,#fe3916 40%,#f83e1e 96%,#ffaf8f)') +
      band(2288, 12, '#f2e8d9') +
      band(2312, 12, '#989699'),
    'transform:skewX(-13deg);box-shadow:0 0 65px #080505aa;filter:blur(4px)',
  );
}

function camera(t, ...points) {
  for (let i = 1; i < points.length; i++) {
    if (t <= points[i][0]) {
      const a = points[i - 1],
        b = points[i],
        p = ramp(t, a[0], b[0]);
      return a.slice(1).map((v, j) => lerp(v, b[j + 1], p));
    }
  }
  return points.at(-1).slice(1);
}

function alarm(t) {
  const [x, y, z] = camera(
    t,
    [3.14, 289, 285, 3.37],
    [4.05, 299, 285, 3.29],
    [4.92, 337, 301, 2.99],
    [6.31, 373, 329, 2.59],
    [7.55, 373, 682, 2.59],
    [8.46, 373, 756, 2.67],
    [10.78, 373, 788, 2.73],
  );
  const q = ramp(t, 7.49, 8.46);
  const left = 960 - x * z,
    top = 540 - y * z;
  let layer = focus('home', 1280, x, y, z);
  if (t < 7) {
    // Hide the secondary filter controls while the camera is tight on the two counters.
    const mask = 1 - ramp(t, 5.4, 6.29);
    for (const [sx, sy, sw, sh] of [
      [525, 126, 220, 45],
      [596, 229, 147, 36],
      [517, 425, 226, 46],
    ]) {
      layer += box(
        '',
        left + sx * z - 1,
        top + sy * z - 1,
        sw * z + 2,
        sh * z + 2,
        '',
        'background:#0e0d12;opacity:' + mask,
      );
    }
    // Rebuild the line from the recorded chart over its own grid.
    const cut = lerp(100, 0, pop(t, 3.22, 6.1));
    layer += box(
      '',
      left + z * (707 - (645 * cut) / 100),
      top + z * 272,
      (z * 645 * cut) / 100,
      z * 131,
      '',
      'background:linear-gradient(90deg,transparent,#0e0d12 26px);',
    );
    const glow = (cx, a, b, color) =>
      box(
        'bullet',
        left + z * cx,
        top + z * 215,
        z * 89,
        4,
        '',
        'background:' +
          color +
          ';box-shadow:none;opacity:' +
          a +
          ';transform-origin:left;transform:scaleX(' +
          b +
          ')',
      );
    layer +=
      glow(24, 1 - ramp(t, 4.33, 5.14), pop(t, 3.4, 3.85), '#fa461d') +
      glow(379, 1 - ramp(t, 5.39, 6.16), pop(t, 4.32, 4.94), '#fba908');
  }
  if (q) {
    const sc = lerp(z, 2.407, q);
    const x0 = 960 - 373 * sc,
      y0 = top + 765 * z + 6 * q;
    layer += box('', left, top + z * 765, 746 * z, 63 * z, '', 'background:#0e0d12');
    layer += cover('', '', 'background:#050409;opacity:' + q * 0.66);
    layer += box(
      '',
      x0,
      y0,
      746 * sc,
      63 * sc,
      crop('home', 1280, 0, 765, 746, 63, sc, 'border-radius:18px;'),
      'border-radius:18px;box-shadow:0 ' +
        30 * q +
        'px ' +
        60 * q +
        'px #000c,0 0 0 ' +
        3 * q +
        'px #fd461b,0 0 110px #da311929;',
    );
    layer += box('bullet', x0, y0 + 29, 8, 63 * sc - 58, '', 'opacity:' + q);
  }
  return layer;
}

function brief(t) {
  const entry = pop(t, 10.65, 11.49);
  const change = ramp(t, 14.13, 15.04);
  const frame = box(
    'screen',
    685,
    139,
    1120,
    788,
    image('home', 0, 0, 1120),
    'border-radius:26px;transform:perspective(1800px) rotateY(' +
      (-12 + 3 * entry + 4 * change) +
      'deg) rotateX(4deg) rotateZ(1.5deg);',
  );
  const intro =
    brand(121, 272, 232) +
    label('Mission<br>Control', 119, 408, 649, 139, 'big') +
    box('bullet', 125, 756, 15, 15) +
    label('Magic Patterns', 164, 740, 431, 37, '', 'letter-spacing:-1px;color:#d9d3cf;font-weight:520');
  let layer =
    bg() +
    cover(
      '',
      intro + frame,
      'opacity:' +
        (1 - change) +
        ';transform:' +
        xy(-590 * change + 156 * (1 - entry), 0) +
        ' scale(' +
        (1 + 0.018 * (t - 11)) +
        ');',
    );
  const p = pop(t, 14.98, 15.63);
  layer += cover(
    '',
    brand(122, 165, 184) +
      label('Workflows', 118, 306, 760, 107, 'big') +
      label('TEMPLATES', 126, 487, 515, 27, 'code muted'),
    fade(p, 0, 70 * (1 - p)),
  );
  for (let i = 0; i < 3; i++) {
    const a = pop(t, 14.89 + i * 0.46, 15.67 + i * 0.46),
      r = lerp(-14, -5, a) + Math.sin(t * 1.4 + i) * 1.1;
    const left = 856 + (i - 1) * 51;
    layer += box(
      'screen',
      left + 900 * (1 - a),
      202 + i * 224 + Math.sin(t * 1.8 + i) * 6,
      856,
      174,
      crop('templates', 1440, 172, 190 + i * 93, 376, 76, 2.29) +
        label('0' + (i + 1), 722, 67, 110, 30, 'code accent'),
      'border-radius:26px;opacity:' +
        a +
        ';transform:perspective(1500px) rotateY(' +
        r +
        'deg) rotateX(6deg) rotateZ(-3deg)',
    );
  }
  return layer;
}

function cursor(x, y, since = 3, alpha = 1) {
  const hit = linear(since, 0, 0.55);
  const dip = Math.sin(Math.PI * linear(since + 0.073, 0, 0.195));
  const ring =
    hit > 0 && hit < 1
      ? box(
          '',
          x - 60,
          y - 60,
          120,
          120,
          '',
          'border:5px solid #ff602c;border-radius:50%;opacity:' +
            (1 - hit) +
            ';transform:scale(' +
            (1 - (1 - hit) ** 3) +
            ')',
        )
      : '';
  const path =
    '<svg width="56" height="65" viewBox="0 0 56 65"><path d="M5 4L49 36L29 39L41 58L30 63L19 42L5 57Z" fill="#fff" stroke="#100e12" stroke-width="3.5" stroke-linejoin="round"/></svg>';
  return (
    ring +
    box(
      'pointer',
      x - 5,
      y - 4,
      56,
      65,
      path,
      'opacity:' + alpha + ';transform-origin:5px 4px;transform:scale(' + (1 - 0.158 * dip) + ')',
    )
  );
}

function headline(lines, x, y, sz, t) {
  return lines
    .map((name, i) => {
      const v = pop(t, 0.25 + i * 0.13, 1.24 + i * 0.12);
      return box(
        '',
        x,
        y + i * sz * 0.993,
        965,
        sz * 1.16,
        label(name, 0, 0, 950, sz, 'big', fade(v, 0, (1 - v) * sz)),
        'overflow:hidden;',
      );
    })
    .join('');
}

function chapter(part, t) {
  const secs = t - part.start * bar;
  const show = pop(secs, 0.37, 1.17),
    p = part.part;
  const names = part.title;
  const shade = p === 3 ? '#09090ce8,#0c0b10df 30%,#0c0b1000 52%' : '#09090cde,#0c0b10bc 22%,#0c0b1000 59%';
  return (
    plate(part.instrument, Math.max(0, Math.round(secs * 30))) +
    cover('', '', 'background:linear-gradient(90deg,' + shade + ');opacity:' + show) +
    label('0' + p + '  /  03', 118, 265, 355, 30, 'code', fade(show, 44 * (1 - show))) +
    box('bullet', 118, 340, 160 * show, 8) +
    headline(names, 112, 395, [0, 129, 107, 122][p], secs - (p === 3 ? 0.322 : 0.184)) +
    brand(127, 826, 209, fade(show, 0, 15 * (1 - show)))
  );
}

function launch(part, t, i) {
  const [name, target, end] = part.steps[i],
    start = i ? part.steps[i - 1][2] : part.desk * bar;
  const ctrl = marks[name].marks;
  const select = ctrl[target];
  const p = ramp(t, start + 0.08, end - 0.18);
  const isList = i === 0;
  const entry = pop(t, start, start + 0.235);
  const hover = ramp(t, end - 0.61, end - 0.21);
  const approach = ramp(t, Math.max(start + 0.026, end - 1.016), end - 0.095);
  const z = lerp(1.355, isList ? 1.622 : 1.473, p);
  const x0 = 960 - z * 720;
  let layer = image(name, x0, 0, 1440 * z);
  let x = x0 + z * select[0],
    y = select[1] * z,
    w = select[2] * z,
    h = select[3] * z;
  if (isList) {
    x = x0 + 169 * z;
    y -= 20 * z;
    w = 1102 * z;
    h = 80 * z;
  } else {
    const punch = ramp(t, start + 0.128, end - 0.229);
    const left = ctrl.run[0] - 5,
      top = select[1] - 9;
    const ww = select[0] + select[2] - left + 7,
      hh = select[3] + 18;
    const factor = lerp(z, 3.94, punch);
    const dx = lerp(x0 + z * left, 960 - (ww * factor) / 2, punch);
    const dy = lerp(z * top, 564 - (hh * factor) / 2, punch);
    if (punch > 0) layer += box('', x0 + z * left, z * top, ww * z, hh * z, '', 'background:#0e0d12');
    layer += cover('', '', 'background:#09080d;opacity:' + 0.856 * punch);
    layer += box(
      '',
      dx,
      dy,
      ww * factor,
      hh * factor,
      crop(name, 1440, left, top, ww, hh, factor, 'border-radius:24px;'),
      'border-radius:24px;box-shadow:0 26px 76px #000a;opacity:' +
        (punch > 0 ? 1 : 0) +
        ';transform:perspective(1450px) rotateX(' +
        -11 * Math.sin(punch * Math.PI) +
        'deg)',
    );
    layer += label(
      part.title.join(' '),
      106,
      297,
      1708,
      62,
      'big',
      'text-align:center;letter-spacing:-.04em;' + fade(ramp(punch, 0.23, 1)),
    );
    x = dx + (select[0] - left) * factor;
    y = dy + (select[1] - top) * factor;
    w = select[2] * factor;
    h = select[3] * factor;
  }
  const tx = x + (isList ? 165 * z : w * 0.68),
    ty = y + h * 0.59;
  const glow = box(
    '',
    x - 3,
    y - 3,
    w + 6,
    h + 6,
    '',
    'border:3px solid #ff542d;border-radius:' +
      (isList ? 17 : 29) +
      'px;box-shadow:0 0 27px #f83e1e60;background:#ff68210a;opacity:' +
      hover,
  );
  return (
    bg() +
    cover('', layer + glow, fade(isList ? 1 : entry, 0, (1 - entry) * 34)) +
    cursor(
      lerp(isList ? 1128 : 539, tx, approach),
      lerp(isList ? 787 : 501, ty, approach) - 88 * Math.sin(approach * Math.PI),
      t - end,
      entry,
    )
  );
}

function rail(part, idx, time, finished, preview) {
  const x = 136,
    top = part.part === 2 ? 93 : 128;
  const fields = part.fields;
  const first = top + (part.part === 2 ? 283 : 330),
    step = part.part === 2 ? 76 : 86;
  let base = label('WORKFLOW   /   0' + part.part, x, top, 626, 24, 'code accent');
  const size = part.part === 2 ? 80 : 92;
  base += label(part.title.join('<br>'), x - 5, top + 53, 666, size, 'big');
  if (preview) return base;
  const progress = Math.max(0, Math.min(idx, fields.length - 1));
  const offset = finished ? progress : Math.max(0, progress - 1 + pop(time, -0.04, 0.45));
  base +=
    box('', x + 21, first + 22, 2, step * (fields.length - 1), '', 'background:#4a454c') +
    box('', x + 21, first + 22, 2, step * offset, '', 'background:#f34a24;');
  for (const [j, field] of fields.entries()) {
    const yes = finished || j < idx;
    const active = !yes && j === idx;
    let inner = yes
      ? '<svg viewBox="0 0 24 24" height="24" width="24" style="position:static"><path d="M4 12L10 18L21 6" stroke="#ff633e" fill="none" stroke-width="2.8" stroke-linejoin="round" stroke-linecap="round"/></svg>'
      : String(j + 1);
    base += box(
      '',
      x,
      first + step * j,
      44,
      44,
      inner,
      'border-radius:50%;align-items:center;justify-content:center;display:flex;font:bold 20px Inter;background:' +
        (active ? '#db3d20' : '#1a191f') +
        ';color:' +
        (active ? 'white' : '#c6c1c3') +
        ';border:2px solid ' +
        (yes ? '#ee542e' : active ? '#ff744c' : '#4a454c') +
        ';',
    );
    base += label(
      field,
      x + 73,
      first + step * j + 1,
      514,
      33,
      '',
      'letter-spacing:-.025em;font-weight:' +
        (active ? 660 : 520) +
        ';color:' +
        (active ? '#fff' : yes ? '#dfd8d3' : '#b8b3b5'),
    );
  }
  return base;
}

function placement(name) {
  const { w, h } = marks[name];
  const z = Math.min(1.527, 966 / h);
  const left = 1260 - w * 0.5 * z,
    top = 540 - h * 0.5 * z;
  return { left, top, z, w, h };
}

function point(name, target) {
  const { left, top, z } = placement(name);
  const [x, y, w, h] = marks[name].marks[target];
  return [left + (x + (target === 'preview' ? 63 : w * 0.56)) * z, top + (y + 0.56 * h) * z];
}

// A slow push toward the evidence yields to the next button before each click.
const moves = [
  [31.37, 32.36, 34.25, 35.05, 2.82, 241],
  [38.57, 39.42, 41.23, 41.99, 2.81, 226],
  [47.09, 48.12, 50.31, 51.36, 2.03, 332],
  [66.17, 66.84, 67.94, 68.66, 2.72, 236],
  [69.12, 69.92, 71.49, 72.29, 2.83, 230],
  [75.83, 76.46, 77.42, 78.12, 2.78, 259],
  [106.32, 107.22, 109.1, 109.96, 2.82, 238],
  [110.47, 111.49, 117.41, 118.47, 2.8, null],
  [119.13, 120, 121.43, 122.29, 2.76, 236],
];
function lensAt(t) {
  const spec = moves.find(([a, , , d]) => a < t && t < d);
  if (!spec) return null;
  const [a, b, c, d, scale, y] = spec;
  const amount = ramp(t, a, b) * (1 - ramp(t, c, d));
  const aim = y ?? 457 + 44 * ramp(t, 112.3, 112.96) - 230 * ramp(t, 115.48, 116.3);
  return { amount, scale, aim };
}

function question(part, t, i) {
  const [key, target, end] = part.steps[i];
  const [prev, prior, start] = part.steps[i - 1];
  const idx = Object.keys(answers[part.title.join(' ')]).indexOf(key.split('-')[1]);
  const review = key.endsWith('review');
  const n = review ? part.fields.length : idx >= 0 ? idx : 1;
  const first = i === 2;
  const at = t - start;
  const { left, top, z, w, h } = placement(key);
  const enter = pop(at, 0, first ? 0.48 : 0.224);
  const lens = lensAt(t);
  const entry = first ? enter : 1;
  const shift = (1 - enter) * (first ? 138 : 16);
  const passive = key === 'read-Audience';
  const head = passive && t < 32.38 ? 'read-empty' : key;
  let pic = image(head, 0, 0, w * z);
  if (passive && t >= 32.38 && t < 34.45) {
    const [ax, ay, aw, ah] = marks[key].marks.answer;
    const { paper, inset, widths } = marks[key].typing;
    const letters = Math.round(widths.length * linear(t, 32.38, 34.34));
    const length = letters ? widths[letters - 1] : 0;
    pic += box(
      '',
      (ax + inset + length) * z,
      (ay + 7) * z,
      (aw - inset - 8 - length) * z,
      (ah - 14) * z,
      '',
      'background:' + paper,
    );
    pic += box('', (ax + inset + length) * z, (ay + 11) * z, 2, 23 * z, '', 'background:#faf7f1;');
  }
  const push = lens?.amount ?? 0;
  const base =
    bg() +
    box(
      '',
      768,
      -80,
      1,
      1250,
      '',
      'background:linear-gradient(transparent,#ffffff2c,transparent);transform:rotate(11deg)',
    ) +
    cover(
      '',
      rail(part, n, at, review, key === 'test-preview'),
      fade(entry * (1 - ramp(push, 0.05, 0.68)), 60 * (1 - entry) - 454 * push, 0),
    );
  let scene = box(
    'screen',
    left + shift,
    top,
    w * z,
    h * z,
    pic,
    'opacity:' + entry + ';border-radius:20px;',
  );
  // Keep the step list visible for these short, one-line answers.
  if (key === 'read-LastSeen' || key === 'read-Format') {
    const amount = ramp(at, 0.17, 0.89) * (1 - ramp(t, end - 0.83, end - 0.18));
    const [ax, ay, aw, ah] = marks[key].marks.answer;
    const pad = 4;
    const scale = lerp(z, 2.41 + 0.065 * ramp(at, 0.6, 2.6), amount);
    const ww = aw + 2 * pad,
      hh = ah + 2 * pad;
    const x = left + (ax - pad) * z + shift;
    const y = top + (ay - pad) * z;
    if (amount > 0) {
      scene += box(
        '',
        left,
        top,
        w * z,
        h * z,
        '',
        'background:#0a090e;border-radius:20px;opacity:' + amount * 0.56,
      );
      scene += box(
        'screen',
        x + (ww * (z - scale)) / 2,
        y + (hh * (z - scale)) / 2,
        ww * scale,
        hh * scale,
        crop(key, w, ax - pad, ay - pad, ww, hh, scale),
        'border-radius:' +
          scale * 11 +
          'px;outline:none;box-shadow:0 20px 46px rgba(6,4,10,' +
          amount * 0.57 +
          ');transform:perspective(1800px) rotateX(' +
          Math.sin(amount * Math.PI) * -9 +
          'deg)',
      );
    }
  }
  if (key === 'test-preview') {
    const u = pop(at, 0.068, 0.555);
    const lx = 19,
      ly = 300,
      ww = 474,
      hh = 189,
      big = 1.75;
    const targetX = left + lx * z,
      targetY = top + ly * z;
    const factor = lerp(z, big, u),
      dx = lerp(targetX, 98, u),
      dy = lerp(targetY, 456, u);
    scene += box(
      '',
      targetX,
      targetY,
      ww * z,
      hh * z,
      '',
      'border:2px solid #fa5127;border-radius:15px;opacity:' + u,
    );
    scene += box(
      'screen',
      dx,
      dy,
      ww * factor,
      hh * factor,
      crop(key, w, lx, ly, ww, hh, factor),
      'opacity:' +
        u +
        ';border-radius:21px;outline:2px solid #f96837;transform:perspective(1480px) rotateY(' +
        (8 - 10 * u) +
        'deg)',
    );
  }
  const [tx, ty] = point(key, target);
  let [sx, sy] = first ? [1493, 476] : point(prev, prior);
  let move = ramp(t, Math.max(start + 0.05, end - 1.057), end - 0.105);
  const sin = Math.sin(move * Math.PI);
  let px = lerp(sx, tx, move) + 22 * sin,
    py = lerp(sy, ty, move) - 27 * sin;
  if (passive) {
    const [ax, ay] = point(key, 'answer');
    const enter = ramp(t, 31.17, 32.04);
    px = lerp(lerp(sx, ax, enter), tx, move);
    py = lerp(lerp(sy, ay, enter), ty, move);
  } else if (target === 'go' && prior === 'go' && !first) {
    // Between consecutive Next presses the pointer rests just outside the label.
    px -= 48 * sin;
    py -= 15 * sin;
  }
  const clickTime = passive && t >= 32.06 ? 32.06 : start;
  const enterSince = t - clickTime;
  const rest = key === 'hill-cost-tip' ? 1 : 1 - 0.75 * ramp(enterSince, 0.33, 0.672) * (1 - move);
  const alpha = entry * Math.max(0.15, rest);
  const [mx, my, mw, mh] = marks[key].marks[target];
  if (t > end - 0.43 && target !== 'preview') {
    scene += box(
      '',
      left + mx * z - 5,
      top + my * z - 5,
      mw * z + 10,
      mh * z + 10,
      '',
      'border:2px solid #ffa17a;box-shadow:0 0 24px #d9452877;border-radius:14px;opacity:' +
        ramp(t, end - 0.43, end - 0.125),
    );
  }
  scene += cursor(px, py, enterSince, alpha);
  if (!lens) return base + scene;
  const k = lerp(1, lens.scale / z, push);
  const dx = lerp(1260, 960, push) - 1260 * k;
  const dy = lerp(top, 540 - lens.aim * lens.scale, push) - top * k;
  return base + cover('', scene, 'transform-origin:0 0;transform:' + xy(dx, dy) + ' scale(' + k + ')');
}

function wizard(part, t) {
  const start = part.start * bar,
    desk = part.desk * bar;
  const ending = part.steps.at(-1)[2] + 0.24;
  let content = '';
  if (t < desk) {
    content = chapter(part, t);
  } else if (t < ending) {
    let index = part.steps.findIndex((s) => t < s[2] + 0.078);
    if (index < 0) index = part.steps.length - 1;
    content = index < 2 ? launch(part, t, index) : question(part, t, index);
  } else {
    content = outcome(part, t, ending);
  }
  const end = part.part === 3 ? 60 * bar : workflowCuts[part.part].start * bar;
  return (
    content +
    swipe(t, start, 0.61, part.part === 2 ? -1 : 1) +
    swipe(t, desk, 0.474) +
    swipe(t, ending, 0.49) +
    swipe(t, end, 0.61, part.part === 1 ? -1 : 1)
  );
}
function outcome(part, t, ending) {
  if (part.key === 'read') return incident(t, ending, false);
  if (part.key === 'test') return goals(t, ending);
  if (t < 87.78) return ranking(t, ending) + swipe(t, 87.78, 0.47);
  if (t < 92.14) return cases(t) + swipe(t, 87.78, 0.47) + swipe(t, 92.14, 0.47);
  return incident(t, 92.14, true) + swipe(t, 92.14, 0.47);
}

function titlebar(txt, a) {
  return (
    brand(109, 93, 185) +
    label(
      txt,
      891,
      104,
      909,
      25,
      'code muted',
      'text-align:right;' + fade(pop(a, 0, 0.71), 42 * (1 - pop(a, 0, 0.71))),
    ) +
    box('', 110, 194, 1693 * pop(a, 0, 0.674), 2, '', 'background:#ffffff24;')
  );
}

function incident(t, start, paired) {
  const time = t - start,
    s = pop(time, 0, 1.13),
    update = paired ? ramp(time, 3.24, 4.28) : pop(time, 1.6, 2.8);
  const t1 = paired ? 'Release alerts' : 'Handoff';
  const surface = (index, top, name, owner, kind, colour, value, heading, amount) => {
    const w = 1480,
      h = 303;
    const lit = colour === '#fa522e';
    const title = label(name, 162, 41, 855, 34, '', 'font-weight:550;color:#cfcac5;letter-spacing:-1px');
    const number = label(owner, 159, 113, 944, 70, 'big', 'font-weight:630;letter-spacing:-.05em');
    const footer = label(heading, 164, 219, 1067, 30, 'muted');
    const icon = box(
      '',
      49,
      49,
      73,
      73,
      lit ? '!' : '✓',
      'font-size:48px;line-height:66px;text-align:center;font-weight:520;color:' +
        colour +
        ';border:4px solid ' +
        colour +
        ';border-radius:50%;',
    );
    const badge = box(
      '',
      1102,
      105,
      311,
      95,
      label(kind, 0, 24, 311, 39, '', 'text-align:center;font-weight:550;color:' + colour),
      'background:' + colour + '17;border-radius:20px;border:1px solid ' + colour + '65;',
    );
    const etch = box('', 0, 9, 10, 285, '', 'background:' + colour + ';box-shadow:0 0 35px ' + colour + '96');
    return box(
      'screen',
      212 + 650 * (1 - amount),
      top,
      w,
      h,
      title + number + footer + icon + badge + etch,
      'background:linear-gradient(112deg,#25242c,#15151b);border-radius:35px;opacity:' +
        amount +
        ';transform:perspective(1870px) rotateY(' +
        (-6 + 4 * s + index) +
        'deg) rotateX(' +
        (-17 * (1 - amount) + 4) +
        'deg) rotateZ(' +
        (-1 + Math.sin(time) * 0.65 + index * 0.32) +
        'deg);',
    );
  };
  const overview = cover('', image('home', -190, -223, 2230), 'opacity:' + 0.19 * s + ';filter:blur(9px)');
  const card = surface(
    0,
    paired ? 314 - 31 * update : 390 - 38 * update,
    t1 + '   /   #31    ·    Pro',
    'Check deployment target',
    'Failed',
    '#fa522e',
    1,
    'Acceptance uncertain. Inspect Tutti before retrying.',
    s,
  );
  let second = '';
  if (paired)
    second = surface(
      1,
      655 + 25 * (1 - update),
      'History   /   A2',
      'Retry passed',
      'Recovered',
      '#57d6a6',
      2,
      'No further action required.',
      update,
    );
  else second = label('10:13:00 UTC', 248, 765, 1143, 27, 'code muted', fade(update, 22 * (1 - update)));
  return (
    bg() +
    overview +
    titlebar(paired ? 'Priority rule   /   Example' : 'Draft   /   Example', time) +
    card +
    second
  );
}

function tile(x, y, w, h, txt, cs = '') {
  return box(
    'screen',
    x,
    y,
    w,
    h,
    txt,
    'background:linear-gradient(154deg,#2b2a33,#16161c 85%);border-radius:33px;' + cs,
  );
}

function ranking(t, start) {
  const u = t - start,
    scores = practice(answers),
    best = Math.min(...scores.map((d) => d.cost));
  const active = ramp(t, 85.66, 86.52);
  let layer = bg() + titlebar('Example replay   /   Six practice cases', u);
  for (const [i, row] of scores.entries()) {
    const a = pop(u, 0.185 * i, 0.795 + 0.185 * i),
      lift = row.cost === best ? active : 0;
    const ink = lift ? '#ff5630' : '#a9a8af';
    let face =
      label(row.name, 55, 37, 225, 48, 'code') +
      label(row.cost, 48, 135, 390, 207, 'big') +
      label('Cost', 62, 384, 170, 39, 'muted') +
      box(
        '',
        62,
        491,
        369,
        21,
        box('', 0, 0, (row.cost / 12) * 369 * a, 21, '', 'border-radius:16px;background:' + ink),
        'border-radius:16px;background:#08090c',
      );
    if (lift)
      face += box(
        '',
        370,
        42,
        71,
        71,
        '✓',
        'background:#eb4020;font-size:44px;line-height:70px;text-align:center;border-radius:50%;' +
          fade(lift),
      );
    layer += tile(
      162 + 548 * i,
      343 + 196 * (1 - a) - 52 * lift,
      491,
      572,
      face,
      'opacity:' +
        a +
        ';outline:2px solid ' +
        (lift ? '#f55935' : '#55515b') +
        ';transform:perspective(1300px) rotateY(' +
        (1 - i) * 10 +
        'deg) rotateX(' +
        (33 * (1 - a) + 2) +
        'deg) scale(' +
        (1 + 0.081 * lift) +
        ')',
    );
  }
  return layer;
}

function cases(t) {
  const u = t - 87.78;
  let layer = bg() + titlebar('Unseen cases   /   Comparison', u);
  for (const [i, key] of ['Without guide', 'With v2'].entries()) {
    const w = 783;
    const p = pop(u, 0.15 * i, 0.755 + 0.15 * i);
    let text =
      label(key, 0, 105, w, 81, 'big', 'text-align:center;') +
      box('bullet', 0.5 * w - 42, 61, 84, 6, '', 'background:' + (i ? '#f3562b' : '#c5c1b9'));
    for (let j = 0; j < 4; j++) {
      const a = pop(u, 0.67 + 0.195 * j, 1.22 + 0.195 * j);
      const pass = 1.54 + j * beat;
      const lit = ramp(u, pass - 0.13, pass + 0.15) * (1 - ramp(u, pass + 0.38, pass + 0.68));
      const line = box('bullet', 33, 120, 75, 4, '', 'opacity:' + lit);
      text += box(
        '',
        75 + j * 163,
        293 + 66 * (1 - a) - 15 * lit,
        143,
        144,
        label('B' + (j + 1), 0, 42, 143, 45, 'code', 'text-align:center;') + line,
        'background:#121218;border:2px solid #49484d;color:#f2eae7;border-radius:18px;opacity:' +
          a +
          ';box-shadow:0 0 0 3px rgba(242,84,35,' +
          lit +
          '),0 10px 25px rgba(246,75,28,' +
          lit * 0.22 +
          ')',
      );
    }
    layer += tile(
      142 + 853 * i,
      321 + 150 * (1 - p),
      w,
      529,
      text,
      'opacity:' + p + ';transform:perspective(1350px) rotateY(' + (1 - 2 * i) * 6 + 'deg) rotateX(3deg)',
    );
  }
  return layer;
}

function goals(t, start) {
  const u = t - start;
  let layer = bg() + titlebar('Job #31   /   Test targets', u);
  for (const [i, [name, value]] of [
    ['Clicks', '1'],
    ['Scrolls', '0'],
    ['Queue', 'Visible'],
  ].entries()) {
    const s = pop(u, i * 0.143, 0.76 + i * 0.143);
    const text =
      label(name, 55, 51, 408, 46, 'muted', 'font-weight:510;letter-spacing:-1px;') +
      label(value, 49, i === 2 ? 218 : 163, 433, i === 2 ? 118 : 187, 'big') +
      box('bullet', 58, 397, 367 * s, 7);
    layer += tile(
      146 + i * 554,
      341 + 173 * (1 - s),
      489,
      480,
      text,
      'opacity:' + s + ';transform:perspective(1300px) rotateY(' + (1 - i) * 8 + 'deg) rotateX(4deg)',
    );
  }
  return layer;
}

// The physical ring and the flat mark share a centre for the last match cut.
function endMark(time, alone = false) {
  const travel = ramp(time, alone ? 0.075 : 0.3, 1.13),
    clip = pop(time, alone ? 0.422 : 0.62, 1.31);
  const match = alone ? 1 : ramp(time, -0.08, 0.492);
  const z = lerp(4.62, lerp(1.16, 0.984, travel), match) + 0.016 * ramp(time, 1.11, 2.125);
  const width = 783 * z;
  const cx = lerp(960, 960 - (width * 109) / 290, travel);
  const mark = box(
    '',
    cx - (width * 36) / 290,
    540 - (width * 38) / 290,
    width,
    (width * 76) / 290,
    brand(0, 0, width),
    'clip-path:inset(0 ' + 70.7 * (1 - clip) + '% 0 0);',
  );
  const glow = box(
    '',
    cx - 480,
    60,
    960,
    960,
    '',
    'opacity:' + (1 - 0.68 * clip) + ';background:radial-gradient(closest-side,#ff46181f,transparent)',
  );
  const backdrop = cover('', '', 'background:radial-gradient(ellipse at center,#19181d,#0c0b0f 72%)');
  const out = ramp(time, 1.83, 2.132);
  return (
    cover('', backdrop + glow + mark, 'opacity:' + (alone ? 1 : ramp(time, -0.22, 0.051)) + ';') +
    cover('', '', 'background:black;opacity:' + out)
  );
}

function ident(t) {
  const local = t - finalSwipe;
  const f = Math.min(141, Math.round(local * 30 + 36 * ramp(local, 0, 1.97)));
  const end = t - (timing.duration - bar);
  return (end < 0.15 ? plate('ident', f) : '') + endMark(end) + swipe(t, finalSwipe);
}

function patterns(t) {
  const enter = pop(t, 128.53, 129.74);
  const shift = ramp(t, 131.72, 132.72),
    copy = ramp(t, 134.4, 135.37);
  const scale = lerp(0.967, 1.16, shift) - 0.5 * copy;
  const x = lerp(784, 225, shift) - 143 * copy;
  const y = lerp(189, 231, shift) - 12 * copy;
  const w = 1280 * scale;
  const top =
    label('Magic Patterns', 105, 70, 1118, 58, 'big') +
    label('Tutti Mission Control', 1104, 88, 709, 28, 'code muted', 'text-align:right;');
  const content = [
    [128.81, 'Read for Context', 'Inspect #31 before retrying'],
    [129.99, 'Hill Climb on My Judgment', 'Blockers first'],
    [131.03, 'Principal Engineer', 'One click · No scrolling'],
  ];
  let chips = '';
  for (const [j, [at, name, goal]] of content.entries()) {
    const p = pop(t, at, at + 0.72);
    const face =
      label('0' + (j + 1), 31, 26, 101, 25, 'code accent') +
      label(name, 105, 27, 491, 26, 'muted') +
      label(goal, 29, 93, 581, 43, 'big', 'letter-spacing:-.04em;');
    chips += box(
      'glass',
      102,
      248 + 210 * j,
      613,
      180,
      face,
      fade(p * (1 - shift), -110 * (1 - p) - 730 * shift, 15 * (1 - p)),
    );
  }
  const frame = (isCopy) => {
    const z = isCopy ? copy : 1;
    const xx = isCopy ? x + 932 + (1 - z) * 170 : x + 430 * (1 - enter);
    const yy = y + 61;
    const name = isCopy ? 'Live  ·  Copy' : 'Live';
    const highlight = isCopy ? '#fe542e' : '#817d80';
    const bar = box(
      '',
      0,
      -62,
      590,
      48,
      box('bullet', 0, 12, 13, 13, '', 'background:' + highlight + ';box-shadow:none') +
        label(name, 33, 0, 379, 31, '', 'font-weight:550;letter-spacing:-.025em;') +
        (isCopy ? '' : label('•••', 164, 4, 91, 25, 'muted', 'letter-spacing:.1em;')),
    );
    const slide = box(
      'screen',
      0,
      0,
      w,
      (w * 900) / 1280,
      image(isCopy ? 'overview' : 'home', 0, 0, w),
      'border-radius:12px;outline:3px solid ' + highlight,
    );
    const r = lerp(-12, -2, shift) * (1 - copy) + (isCopy ? 4 * copy : -4 * copy);
    return box(
      '',
      xx,
      yy,
      w,
      (w * 900) / 1280,
      bar + slide,
      'transform:perspective(2640px) rotateY(' +
        r +
        'deg) rotateX(' +
        (4 - 2 * shift) +
        'deg) rotateZ(' +
        (-1.3 + 1.3 * shift) +
        'deg);opacity:' +
        z,
    );
  };
  const menu = ramp(t, 132.8, 132.94) * (1 - ramp(t, 134.39, 134.53));
  const selection = ramp(t, 133.24, 133.96);
  const context = box(
    'screen',
    375,
    286,
    424,
    106,
    box(
      '',
      11,
      11,
      402,
      84,
      label('Duplicate frame', 74, 19, 302, 33, '', 'letter-spacing:-1px;') +
        box('', 29, 27, 24, 25, '', 'border:3px solid #eee;border-radius:4px') +
        box('', 22, 34, 24, 25, '', 'border:3px solid #eee;border-radius:4px;background:#25232b'),
      'background:rgba(182,61,30,' + selection + ');border-radius:10px;',
    ),
    'border-radius:20px;' + fade(menu, 0, (1 - menu) * 16),
  );
  const [cx, cy] = camera(t, [131.63, 1115, 713], [132.64, 391, 253], [133.22, 391, 253], [134.14, 659, 342]);
  return (
    bg() +
    chips +
    frame(false) +
    (copy ? frame(true) : '') +
    top +
    context +
    cursor(
      cx,
      cy,
      t - (t < 134.33 ? 132.78 : 134.35),
      ramp(t, 131.73, 132.42) * (1 - ramp(t, 134.48, 135.19)),
    ) +
    swipe(t, 60 * bar) +
    swipe(t, 63.5 * bar, 0.54)
  );
}

// Interpolate the exact input positions that rehearse.mjs plays against study.html.
function hand(t) {
  const start = [136.75, 1055, 507];
  let prev = start;
  for (const step of actions) {
    const [end, x, y, id] = step;
    if (t < end) {
      const span = id === 'drop' ? 1.22 : 0.9;
      const a = id === 'drop' ? prev[0] : Math.max(prev[0] + 0.065, end - span);
      const b = end - (id === 'drop' ? 0.035 : 0.083);
      const u = ramp(t, a, b);
      const arc = Math.sin(u * Math.PI);
      const strength = id === 'drop' ? 42 : Math.min(40, Math.hypot(x - prev[1], y - prev[2]) * 0.132);
      return [lerp(prev[1], x, u) + arc * strength * 0.17, lerp(prev[2], y, u) - strength * arc];
    }
    prev = step;
  }
  return prev.slice(1, 3);
}

function dashboard(t) {
  const study = window.MissionStudy,
    s = study.initial();
  const v = {};
  const typing = (text, a, b) =>
    text.slice(0, Math.min(text.length, Math.floor((text.length + 1) * linear(t, a, b))));
  const [mx, my] = hand(t);
  let last = 136,
    next = Infinity;
  for (const [when, , , id] of actions) {
    if (t < when) {
      next = when;
      break;
    }
    last = when;
    if (t < when + 0.063) break;
    switch (id) {
      case 'name':
        v.hot = t < 144.13 ? 'name' : '';
        study.act(s, id, typing('Release Watch', 142.34, 143.59));
        break;
      case 'title':
        v.hot = t < 151.97 ? 'title' : '';
        study.act(s, id, t < 149.57 ? 'Events' : typing('Release alerts', 149.61, 151.13));
        break;
      case 'drop':
        study.act(s, id, 0);
        break;
      default:
        study.act(s, id);
    }
  }
  if (t >= 158.62) {
    study.act(s, 'advance');
    v.count = ramp(t, 158.62, 159.09);
  }
  if (s.dialog) {
    const since = t - { new: 141.343, edit: 145.833, job: 174.123 }[s.dialog];
    const rise = pop(since, 0, 0.268);
    v.effect = fade(rise, 0, 18 * (1 - rise));
  }
  if (s.dialog === 'edit') {
    const items = s.draft.tiles,
      rect = study.slots(items);
    const reordered = [...items].sort((a, b) => Number(b.id === 'events') - Number(a.id === 'events'));
    const standard = reordered.map((t) => ({ ...t, wide: false }));
    const before = study.slots(standard);
    const reflow = ramp(t, 153.28, 153.96),
      wide = ramp(t, 154.923, 155.42);
    const slide = (p, a, b) => ({ x: lerp(a.x, b.x, p), y: lerp(a.y, b.y, p), w: lerp(a.w, b.w, p) });
    v.place = (item, i, place) => {
      if (t < 152.86) return place;
      const active = item.id === 'events';
      const slot = before[reordered.indexOf(item)];
      if (t < 154.113) {
        if (!active) return slide(reflow, rect[i], slot);
        const p = ramp(t, 152.85, 153.07),
          q = 1 - ramp(t, 153.78, 154.112);
        const card = slide(q, slot, { x: place.x + mx - 684, y: place.y + my - 376, w: place.w });
        const lift = p * q;
        card.css =
          'z-index:6;transform:scale(' +
          (1 + 0.079 * lift) +
          ') rotate(' +
          -4 * lift +
          'deg);box-shadow:0 ' +
          30 * lift +
          'px ' +
          51 * lift +
          'px #000b;border-color:#ff613b;';
        return card;
      }
      return slide(wide, slot, place);
    };
  }
  for (const [at, dir] of [
    [156.293, 1],
    [160.933, -1],
    [162.433, 1],
  ]) {
    if (t >= at && t < at + 0.49) {
      const rise = pop(t, at, at + 0.49);
      v.layout = fade(0.45 + 0.55 * rise, dir * (1 - rise) * 92, 0);
    }
  }
  const pulse = pop(t, 171.18, 172.31);
  v.pulse =
    pulse * (0.61 + 0.39 * Math.sin(6 * t)) + 0.65 * pop(t, 156.3, 156.64) * (1 - ramp(t, 156.66, 157.49));
  const [x, y, z] = camera(
    t,
    [136, 640, 360, 1.5],
    [136.82, 640, 360, 1.5],
    [138.5, 508, 171, 3.18],
    [140.53, 555, 161, 3.36],
    [141.46, 640, 354, 2.61],
    [142.49, 640, 348, 3.08],
    [143.95, 640, 348, 3.15],
    [145.27, 838, 195, 2.8],
    [145.72, 838, 195, 2.8],
    [146.38, 636, 355, 1.73],
    [147.07, 649, 353, 1.73],
    [148.04, 862, 373, 2.24],
    [149.64, 909, 407, 2.58],
    [151.36, 909, 412, 2.58],
    [152.47, 640, 349, 1.79],
    [153.74, 603, 348, 1.89],
    [155.18, 622, 360, 1.81],
    [155.72, 662, 360, 1.74],
    [156.21, 662, 360, 1.74],
    [156.91, 640, 360, 1.5],
    [157.62, 640, 360, 1.5],
    [158.59, 418, 350, 2.25],
    [159.51, 418, 350, 2.25],
    [160.13, 585, 231, 2.34],
    [160.89, 585, 231, 2.34],
    [161.36, 634, 342, 1.59],
    [162.36, 619, 269, 2.06],
    [163.11, 640, 360, 1.5],
    [165.98, 631, 352, 1.535],
    [168.22, 603, 327, 1.6],
    [169.02, 640, 360, 1.5],
    [171.11, 640, 360, 1.5],
    [172.67, 378, 212, 2.56],
    [173.91, 370, 208, 2.6],
    [174.43, 640, 357, 2.31],
    [175.54, 640, 354, 2.41],
  );
  const left = 960 - x * z,
    top = 540 - y * z;
  // Settle on the matching Magic Patterns captures between interactions.
  const live = ramp(t, 162.92, 163.16) * (1 - ramp(t, 170.76, 171.07));
  const details = ramp(t, 174.35, 174.54);
  const photo = live
    ? image('release-watch', 0, 0, 1280, fade(live))
    : details
      ? image('job-31', 0, 0, 1280, 'z-index:12;' + fade(details))
      : '';
  let retained = '';
  if (t > 162.53 && t < 165.81) {
    const filter = pop(t, 162.78, 163.29) * (1 - ramp(t, 164, 164.63));
    const header = pop(t, 163.18, 163.92) * (1 - ramp(t, 164.54, 165.49));
    retained =
      box(
        '',
        1178,
        134,
        73,
        28,
        '',
        'border:1.6px solid #ff663b;box-shadow:0 0 12px #ef481d7c;opacity:' + filter + ';border-radius:5px;',
      ) + box('bullet', 24, 164, 119 * header, 2.5, '', 'opacity:' + header);
  }
  const sheet = box(
    '',
    left,
    top,
    1280,
    900,
    study.markup(s, v) + photo + retained,
    'transform-origin:0 0;transform:scale(' + z + ')',
  );
  const returning = Number.isFinite(next) ? ramp(t, next - 1, next - 0.51) : 0;
  const idle = 1 - (t > 156.4 ? 1 : 0.91) * ramp(t - last, 0.44, 0.93) * (1 - returning);
  const opacity =
    ramp(t, 137, 137.84) * (1 - ramp(t, 174.17, 174.48)) * (t >= 152.68 && t <= 154.34 ? 1 : idle);
  let layer = sheet + cursor(left + mx * z, top + my * z, t - last, opacity);
  if (t >= 167.86 && t < 169.21) {
    layer = plate('clock', Math.round(39 + (t - 167.86) * 30));
  }
  return (
    layer +
    swipe(t, 63.5 * bar, 0.54) +
    swipe(t, 167.86, 0.47, -1) +
    swipe(t, 169.21, 0.47) +
    swipe(t, finalSwipe)
  );
}

function poster() {
  return (
    plate('context', 119) +
    cover('', '', 'background:linear-gradient(90deg,#08080cfa,#121018b3 30%,transparent 62%)') +
    brand(119, 121, 228) +
    label('The<br>handoff', 103, 327, 874, 189, 'big', 'letter-spacing:-.081em;') +
    box('bullet', 118, 807, 93, 9) +
    label('Mission Control', 118, 861, 784, 45, '', 'font-weight:570;letter-spacing:-.035em;') +
    label('24   /   03:00', 124, 942, 665, 25, 'muted code')
  );
}

function draw(t) {
  if (query.has('poster')) return poster();
  if (query.has('tail')) return endMark(t, true) + swipe(t, 0, 0.61, query.get('tail') === '1' ? -1 : 1);
  if (t < 20 * beat)
    return (
      (t < 6 * beat ? plate('clock', Math.floor(t * 30)) : alarm(t)) +
      swipe(t, 6 * beat) +
      swipe(t, 20 * beat)
    );
  if (t < 9 * bar) return brief(t) + swipe(t, 20 * beat) + swipe(t, 28 * beat, 0.47) + swipe(t, 9 * bar);
  if (t < 60 * bar)
    return wizard(
      workflowCuts.findLast((part) => t >= part.start * bar),
      t,
    );
  if (t < 63.5 * bar) return patterns(t);
  if (t < finalSwipe) return dashboard(t);
  return ident(t);
}

export async function mount() {
  answers = await (await fetch('inputs.json')).json();
  marks = await (await fetch('shots/paths.json')).json();
  await Promise.all([document.fonts.load('700 128px Inter'), document.fonts.load('500 24px Jet')]);
  window.filmErrors = [];
  window.Film = { timing, backend: 'Blender Cycles + browser stage' };
  window.filmDuration = timing.duration;
  window.seek = async (t) => {
    stage.innerHTML = draw(t);
    await Promise.all(
      Array.from(stage.querySelectorAll('img'), (im) =>
        im.decode().catch(() => {
          throw Error(im.src);
        }),
      ),
    );
  };
  await window.seek(0);
}
