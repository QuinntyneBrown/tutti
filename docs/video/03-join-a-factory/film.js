// J03 · Join a factory. Scenes are keyed to narration.json; see docs/video/README.md.
import { film, cursor, cursorHtml, typeCode, ease, easeOut, span, lerp } from '../assets/film-runtime.js';

const S = window.FILM_SHOTS;
const win = (shot, { x, y, w, h, scale = 1, title = 'tutti', at = 0.1 }) =>
  `<div class="window" data-at="${at}" style="left:${x}px;top:${y}px;width:${w}px">
     <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${title}</span></div>
     <div class="window__view" style="height:${h}px"><img class="window__shot" src="shots/${shot}.png" style="width:${S[shot].width * scale}px"></div>
   </div>`;
const codeWin = (title, body, at, style) =>
  `<div class="window" data-at="${at}" style="${style}"><div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${title}</span></div><pre class="code">${body}</pre></div>`;
const ring = (w, { x = 0, y = 0, scale = 1, spin = 0, tilt = 0 }) => {
  w.ring.visible = true; w.ring.position.set(x, y, 0); w.ring.scale.setScalar(scale); w.ring.rotation.set(tilt, spin, 0);
};
const K = 0.833, OX = 160, OY = 134; // full-page shots in a 1600-wide window

film({
  scenes: {
    open: {
      html: `<div class="block" style="left:140px;top:340px">
          <div class="kicker rise" data-at="0.3">Journey 3</div>
          <h1 class="headline rise" data-at="0.6">Join a<br><span class="accent">factory</span></h1>
          <p class="lead rise" data-at="1.6">One code. Encrypted from the first packet.</p>
        </div>`,
      world(w, s) {
        ring(w, { x: 4.6, scale: 1.05, spin: s.t * 0.3, tilt: 0.35 });
        // A new computer flies in from far away and takes its place on the ring.
        const x = ease(span(s.local, 2, 6));
        w.nodes[4].position.set(lerp(-14, -2.853, x), lerp(6, 0.927, x), lerp(-20, 0, x));
      },
    },
    paste: {
      html: `${win('welcome', { x: OX, y: 90, w: 1600, h: 880, scale: K })}
        ${win('join', { x: OX, y: 90, w: 1600, h: 880, scale: K, at: 3.6 })}
        <div class="label rise" data-at="5.4" style="left:1200px;top:520px">Paste the code</div>
        ${cursorHtml}`,
      update(el, s) {
        cursor(el, s.local, [1500, 980], [OX + 1341 * K, OY + 741 * K], 0.8, 3);
        if (s.local > 3.4) cursor(el, s.local, [OX + 1341 * K, OY + 741 * K], [OX + 959 * K, OY + 537 * K], 3.6, 5.4);
        if (s.local > 6.4) cursor(el, s.local, [OX + 959 * K, OY + 537 * K], [OX + 1165 * K, OY + 674 * K], 6.6, 8.6);
      },
    },
    code: {
      html: `<div class="block" style="left:1300px;top:300px">
          <div class="kicker rise" data-at="0.3">The join code</div>
          <h2 class="headline headline--md rise" data-at="0.6">Name + secret,<br><span class="accent">base32</span></h2>
          <p class="caption-chip rise" data-at="6" style="margin-top:30px;font-size:30px">STUD-I07K-9X02-…-X7RD</p>
        </div>
        ${codeWin('backend/src/Tutti.Node/Factory/JoinCode.cs', `<span class="code__k">public const string</span> Alphabet = <span class="code__s">"0123456789ABCDEFGHJKMNPQRSTVWXYZ"</span>;

<span class="code__k">public static string</span> Encode(<span class="code__k">string</span> name, <span class="code__k">byte</span>[] secret)
{
    payload[<span class="code__n">0</span>] = Version;
    secret.CopyTo(payload, <span class="code__n">1</span>);
    StrictUtf8.GetBytes(name, payload.AsSpan(<span class="code__n">1</span> + secret.Length));

    <span class="code__k">var</span> text = <span class="code__k">new</span> StringBuilder(ToBase32(payload));
    <span class="code__mark"><span class="code__k">var</span> checksum = Checksum(payload);</span>
    ...
}`, 0.2, 'left:110px;top:200px;width:1130px')}`,
      update(el, s) { typeCode(el, s.local, 0.5, 8); },
    },
    invalid: {
      html: `${win('invalid', { x: 110, y: 120, w: 1100, h: 820, scale: 1.2 })}
        <div class="block" style="left:1300px;top:330px">
          <div class="kicker rise" data-at="0.4">One character off</div>
          <h2 class="headline headline--md rise" data-at="0.8">Checksum<br><span class="accent">fails</span></h2>
          <p class="caption-chip rise" data-at="4" style="margin-top:30px;font-size:28px">400 · join-code-invalid</p>
        </div>`,
      update(el) { el.querySelector('.window__shot').style.transform = 'translate(-560px, -400px)'; },
      world(w, s) { w.ico.visible = true; w.ico.material.opacity = 0.2; w.ico.position.set(7.5, -3, -4); w.ico.rotation.set(s.t * 0.2, s.t * 0.3, 0); },
    },
    limit: {
      html: `<div class="block" style="left:140px;top:300px">
          <div class="kicker rise" data-at="0.3">Rate limit</div>
          <h2 class="headline headline--md rise" data-at="0.6"><span class="accent">5</span> failures<br>a minute</h2>
          <div class="label rise" data-at="5.6" style="position:relative;display:inline-block;margin-top:40px">429 · Retry-After</div>
        </div>`,
      world(w, s) {
        // Five attempts stack up; the sixth is held back.
        w.slots.visible = true; w.slots.position.set(5.5, -3, 0); w.slots.scale.setScalar(1.3); w.slots.rotation.y = s.t * 0.4;
        w.slots.children.forEach((b, i) => { b.material.opacity = easeOut(span(s.local, 0.5 + i * 0.8, 1 + i * 0.8)); b.material.color.set(i < 3 ? '#e8432a' : '#f6f3ee'); });
        w.ico.visible = true; w.ico.material.opacity = 0.7; w.ico.scale.setScalar(0.45);
        w.ico.position.set(5.5, lerp(5, 2.4, easeOut(span(s.local, 5, 6))), 0); w.ico.rotation.set(s.t, s.t, 0);
      },
    },
    mesh: {
      html: `<div class="block" style="left:140px;top:200px">
          <div class="kicker rise" data-at="0.3">On the wire</div>
          <h2 class="headline headline--md rise" data-at="0.6">Sealed with<br><span class="accent">AES-256-GCM</span></h2>
        </div>
        <div class="card rise" data-at="3" style="left:140px;top:560px;width:620px"><div class="card__title">Datagram</div><div class="card__text" style="font-family:var(--film-mono);font-size:22px">TUTI · version · type · factory ID · sender · seq · clock · nonce · <span class="accent">ciphertext</span> · tag</div></div>
        <div class="card rise" data-at="7" style="left:140px;top:800px;width:620px"><div class="card__text" style="font-family:var(--film-mono);font-size:22px">key = HKDF-SHA256(secret, "tutti-mesh-v1")</div></div>`,
      world(w, s) {
        ring(w, { x: 4.2, scale: 1.1, spin: 0.2 + Math.sin(s.local * 0.3) * 0.2, tilt: 0.45 });
        w.links.forEach((l) => { l.material.opacity = 0.9; });
        w.pulses.forEach((p, i) => { const ph = ((s.local + i * 0.4) % 2) / 2; p.material.opacity = (1 - ph) * 0.8; p.scale.setScalar(1 + ph * 2); });
      },
    },
    alone: {
      html: `${win('alone', { x: OX, y: 90, w: 1600, h: 880, scale: K })}`,
      update(el, s) {
        const z = ease(span(s.local, 0.8, 2.8)), img = el.querySelector('.window__shot');
        img.style.transformOrigin = '0 0';
        img.style.transform = `translate(${-z * 40}px, ${-z * 60}px) scale(${1 + z * 0.8})`;
      },
    },
    close: {
      html: `<div class="block" style="left:0;right:0;top:640px;text-align:center">
          <div class="kicker rise" data-at="0.6">Journey 3 · complete</div>
          <h2 class="headline headline--md rise" data-at="1">Online on every peer in <span class="accent">5 seconds</span></h2>
        </div>`,
      world(w, s) {
        ring(w, { y: 2.2, scale: 0.9, spin: s.t * 0.5, tilt: 0.2 });
        w.pulses.forEach((p, i) => { const ph = ((s.local + i * 0.4) % 2) / 2; p.material.opacity = (1 - ph) * 0.6; p.scale.setScalar(1 + ph * 2); });
      },
    },
  },
});
