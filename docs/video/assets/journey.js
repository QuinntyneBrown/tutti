// Layouts for the narrated journey series. The film runtime owns the clock, swipes and 3D stage.
import { film, cursor, cursorHtml, typeCode, easeOut, span } from './film-runtime.js';

const escape = value => value.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');
const heading = (tag, title, note, size = 68) => `
  <div class="kicker rise" data-at=".3">${escape(tag)}</div>
  <h2 class="headline rise" style="font-size:${size}px" data-at=".65">${title.split('|').map((s, i) => i ? `<span class="accent">${escape(s)}</span>` : escape(s)).join('<br>')}</h2>
  ${note ? `<p class="lead rise" data-at="2.3">${escape(note)}</p>` : ''}`;
const frame = (label, body, style) => `<div class="window" data-at=".3" style="${style}">
  <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${escape(label)}</span></div>${body}</div>`;

function network(w, s, mode, x = 5.1, y = 0, scale = 1) {
  w.ring.visible = true;
  w.ring.position.set(x, y, 0);
  w.ring.scale.setScalar(scale);
  w.ring.rotation.set(.25, Math.sin(s.t * .36) * .55, 0);
  w.nodes.forEach((node, i) => {
    const active = mode === 'single' ? !i : mode === 'join' ? i < 1 + Math.floor(s.local / 1.5)
      : mode === 'drop' ? i !== 2 || s.p < .22 || s.p > .78 : true;
    if (!active) {
      node.material.color.set('#494454');
      node.material.emissive.set('#34313b');
      node.scale.setScalar(.65);
    }
    const phase = (s.local / 2 + .2 * i) % 1;
    w.pulses[i].material.opacity = active ? .52 * (1 - phase) : 0;
    w.pulses[i].scale.setScalar(1 + phase * 2.1);
  });
}

function scene({ tag, title, note, shot, point, cards, code, mode, host = 'tutti.local' }) {
  if (shot) {
    const { width, height: fullHeight } = window.FILM_SHOTS[shot];
    const height = shot === 'computers' ? Math.min(fullHeight, 570) : fullHeight;
    const wide = width / height > 3.3;
    const z = Math.min((wide ? 1600 : 964) / width, (wide ? 360 : 810) / height, 2.25);
    const w = Math.round(width * z), h = Math.round(height * z);
    const x = wide ? (1920 - w) / 2 : 600 - w / 2, y = wide ? 605 : 505 - h / 2;
    const style = wide ? 'left:160px;top:114px;width:1600px' : 'left:1160px;top:255px;width:675px';
    const photo = `<div class="window__view" style="height:${h}px"><img class="window__shot" style="width:${w}px" src="shots/${shot}.png"></div>`;
    return {
      html: `<div class="block" style="${style}">${heading(tag, title, note, wide ? 64 : 60)}</div>` +
        frame(host, photo, `left:${x}px;top:${y}px;width:${w}px`) + (point ? cursorHtml : ''),
      update(el, s) {
        if (point) cursor(el, s.local, [x + w * .8, y + h + 70], [x + w * point[0], y + 44 + h * point[1]], 1.3, 3.7);
      }
    };
  }
  if (code) {
    const size = Math.min(38, Math.floor(980 / Math.max(...code.split('\n').map(line => line.length)) / .62));
    return {
      html: `<div class="block" style="left:125px;top:284px;width:568px">${heading(tag, title, note, 56)}</div>` +
        frame(host, `<pre class="code" style="font-size:${size}px">${escape(code)}</pre>`, 'left:735px;top:320px;width:1070px'),
      update(el, s) { typeCode(el, s.local, .7, s.length * .66); },
      world(w, s) {
        w.ico.visible = true;
        w.ico.position.set(6.3, -2.5, -4);
        w.ico.material.opacity = .38;
        w.ico.rotation.set(s.t * .32, s.t * .18, 0);
      }
    };
  }
  if (cards) {
    const pitch = 1680 / cards.length;
    return {
      html: `<div class="block" style="left:135px;top:128px;width:1330px">${heading(tag, title, note, 66)}</div>` +
        cards.map(([a, b], i) => `<div class="card rise" data-at="${1 + i * 1.65}" style="box-sizing:border-box;top:555px;left:${135 + i * pitch}px;width:${pitch - 33}px;height:310px">
          <div class="kicker">0${i + 1}</div><div class="card__title" style="margin-top:26px">${escape(a)}</div><div class="card__text" style="font-size:28px">${escape(b)}</div></div>`).join(''),
      world(w, s) {
        w.slots.visible = true;
        w.slots.scale.setScalar(.8);
        w.slots.position.set(7.4, 2.5, -2);
        w.slots.rotation.set(.2, s.t * .35, .15);
        w.slots.children.forEach((b, i) => { b.material.opacity = easeOut(span(s.local, .45 * i, .45 * i + .75)); });
      }
    };
  }
  const end = mode === 'end';
  return {
    html: `<div class="block" style="${end ? 'left:115px;right:115px;top:644px;text-align:center' : 'left:135px;width:975px;top:308px'}">${heading(tag, title, note, end ? 64 : 84)}</div>`,
    world(w, s) { network(w, s, mode, end ? 0 : 5.3, end ? 2.25 : 0, (end ? .88 : 1.03) * (.68 + .32 * easeOut(s.p * 4))); }
  };
}

export function journey(scenes) {
  return film({ scenes: Object.fromEntries(Object.entries(scenes).map(([id, def]) => [id, scene(def)])) });
}
