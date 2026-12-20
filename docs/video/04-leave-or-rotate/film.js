// J04 · Leave a factory or rotate its secret. Scenes are keyed to narration.json; see docs/video/README.md.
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
const pulse = (w, local, skip = -1) => w.pulses.forEach((p, i) => {
  const ph = ((local + i * 0.4) % 2) / 2; p.material.opacity = i === skip ? 0 : (1 - ph) * 0.7; p.scale.setScalar(1 + ph * 2);
});
const K = 0.833, OX = 160, OY = 134;

film({
  scenes: {
    open: {
      html: `<div class="block" style="left:140px;top:320px">
          <div class="kicker rise" data-at="0.3">Journey 4</div>
          <h1 class="headline rise" data-at="0.6">Leave, or<br><span class="accent">rotate the secret</span></h1>
        </div>`,
      world(w, s) { ring(w, { x: 5, scale: 1, spin: s.t * 0.3, tilt: 0.35 }); },
    },
    leave: {
      html: `${win('leave', { x: OX, y: 90, w: 1600, h: 880, scale: K })}
        <div class="label rise" data-at="4.6" style="left:1220px;top:470px">Job goes back to the queue</div>
        ${cursorHtml}`,
      update(el, s) {
        const z = ease(span(s.local, 0.6, 2.4)), img = el.querySelector('.window__shot');
        img.style.transformOrigin = '0 0';
        img.style.transform = `translate(${-z * 560}px, ${-z * 330}px) scale(${1 + z * 0.6})`;
        const k = K * 1.6;
        cursor(el, s.local, [1700, 980], [OX - 560 + 1101 * k, OY - 330 + 642 * k], 6, 8.4);
      },
    },
    goodbye: {
      html: `<div class="block" style="left:140px;top:250px">
          <div class="kicker rise" data-at="0.3">Leaving</div>
          <h2 class="headline headline--md rise" data-at="0.6">Broadcast <span class="accent">Leave</span></h2>
          <p class="lead rise" data-at="3.4">Peers mark it offline within 1 s.</p>
          <p class="lead rise" data-at="6.6">Secret deleted. Ledger cleared.</p>
        </div>`,
      world(w, s) {
        ring(w, { x: 4.4, scale: 1.1, spin: 0.15, tilt: 0.3 });
        const x = ease(span(s.local, 2, 6));
        // This computer (top) drifts off the ring and fades to grey.
        w.nodes[0].position.set(0, lerp(3, 5, x), lerp(0, 2, x));
        if (x > 0.3) { w.nodes[0].material.color.set('#55525e'); w.nodes[0].material.emissive.set('#000000'); }
        w.links.forEach((l) => { l.material.opacity = 1 - x; });
        pulse(w, s.local, 0);
      },
    },
    rotate: {
      html: `${win('rotated', { x: OX, y: 90, w: 1600, h: 880, scale: K, at: 4.5 })}
        <div class="block" style="left:140px;top:300px">
          <div class="kicker rise" data-at="0.3" data-out="4">Rotation</div>
          <h2 class="headline headline--md rise" data-at="0.6" data-out="4">A new secret,<br><span class="accent">a new ID</span></h2>
        </div>`,
      update(el, s) {
        const z = ease(span(s.local, 5.5, 7.5)), img = el.querySelector('.window__shot');
        img.style.transformOrigin = '0 0';
        img.style.transform = `scale(${1 + z * 0.5})`;
      },
      world(w, s) {
        ring(w, { x: 4.4, scale: 1.1, spin: 0.2, tilt: 0.3 });
        // The new key travels from the rotating node to every peer.
        w.ico.visible = true; w.ico.scale.setScalar(0.35); w.ico.material.opacity = 0.9; w.ico.rotation.set(s.t * 2, s.t * 2, 0);
        const k = 1 + Math.floor(span(s.local, 0.5, 4) * 3.99);
        const a = w.nodes[1].position, b = w.nodes[Math.min(4, k)].position, f = (span(s.local, 0.5, 4) * 3.99) % 1;
        w.ico.position.set(4.4 + lerp(a.x, b.x, f) * 1.1, lerp(a.y, b.y, f) * 1.1, 1);
        pulse(w, s.local);
      },
    },
    grace: {
      html: `<div class="block" style="left:1320px;top:300px">
          <div class="kicker rise" data-at="0.3">Grace period</div>
          <div class="rise" data-at="0.6"><span class="stat">60</span><span class="stat__unit">seconds</span></div>
          <p class="lead rise" data-at="5">Then the old key is rejected.</p>
        </div>
        ${codeWin('backend/src/Tutti.Node/Factory/SecretRotation.cs', `<span class="code__k">public static readonly</span> TimeSpan Grace =
    TimeSpan.FromSeconds(<span class="code__n">60</span>);
...
<span class="code__k">var</span> secret = RandomNumberGenerator.GetBytes(FactoryService.SecretBytes);
<span class="code__k">var</span> newId = FactoryService.DeriveId(secret);
<span class="code__k">var</span> newKey = MeshKey.Derive(secret);
...
<span class="code__c">// Peers that switch before this node does must still be heard.</span>
<span class="code__mark">mesh?.Codec?.Accept(newId, newKey, time.GetUtcNow() + Grace);</span>`, 0.2, 'left:110px;top:220px;width:1150px')}`,
      update(el, s) { typeCode(el, s.local, 0.4, 7); },
    },
    changed: {
      html: `${win('changed', { x: OX, y: 90, w: 1600, h: 880, scale: K })}
        <div class="label rise" data-at="4" style="left:1000px;top:330px">Enter a new join code</div>`,
      update(el, s) {
        const z = ease(span(s.local, 0.6, 2.6)), img = el.querySelector('.window__shot');
        img.style.transformOrigin = '0 0';
        img.style.transform = `scale(${1 + z * 0.7})`;
      },
    },
    close: {
      html: `<div class="block" style="left:0;right:0;top:640px;text-align:center">
          <div class="kicker rise" data-at="0.6">Journey 4 · complete</div>
          <h2 class="headline headline--md rise" data-at="1">Leave cleanly. <span class="accent">Rotate</span> when a code leaks.</h2>
        </div>`,
      world(w, s) { ring(w, { y: 2.2, scale: 0.9, spin: s.t * 0.5, tilt: 0.2 }); pulse(w, s.local); },
    },
  },
});
