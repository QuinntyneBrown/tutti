// J06 · Consent to accept jobs. Scenes are keyed to narration.json; see docs/video/README.md.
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
const grey = (n) => { n.material.color.set('#55525e'); n.material.emissive.set('#000000'); };
const K = 0.833, OX = 160, OY = 134;

film({
  scenes: {
    open: {
      html: `<div class="block" style="left:140px;top:340px">
          <div class="kicker rise" data-at="0.3">Journey 6</div>
          <h1 class="headline rise" data-at="0.6">Consent to<br><span class="accent">accept jobs</span></h1>
          <p class="lead rise" data-at="2">Your computer. Your call.</p>
        </div>`,
      world(w, s) { ring(w, { x: 4.8, scale: 1.05, spin: s.t * 0.3, tilt: 0.35 }); },
    },
    off: {
      html: `<div class="block" style="left:140px;top:330px">
          <div class="kicker rise" data-at="0.3">Just joined</div>
          <h2 class="headline headline--md rise" data-at="0.6">Not accepting<br><span class="accent">by default</span></h2>
          <p class="lead rise" data-at="4">Queued work waits for other computers.</p>
        </div>`,
      world(w, s) {
        ring(w, { x: 4.6, scale: 1.1, spin: 0.2, tilt: 0.3 });
        grey(w.nodes[0]);
        // Jobs (blocks) arrive and pass this computer by, landing on a peer.
        w.slots.visible = true; w.slots.scale.setScalar(0.35);
        const x = ease(span(s.local, 1, 7));
        w.slots.position.set(4.6 + lerp(0, 3.3, x), lerp(5.5, 1.2, x), 0.5);
        w.slots.children.forEach((b) => { b.material.opacity = 1; });
      },
    },
    toggle: {
      html: `<div class="window" data-at="0.1" style="left:140px;top:90px;width:1000px">
          <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">tutti · Settings</span></div>
          <div class="window__view" style="height:880px"><img class="window__shot" src="shots/settings.png" style="width:${S.settings.width * 1.6}px;transform:translate(-2152px,-180px)"></div>
        </div>
        <div class="block" style="left:1240px;top:360px;width:620px">
          <div class="kicker rise" data-at="0.3">Settings</div>
          <h2 class="headline headline--md rise" data-at="0.6">Turn on<br><span class="accent">Accept jobs</span></h2>
        </div>${cursorHtml}`,
      update(el, s) { cursor(el, s.local, [900, 900], [140 + (1858 - 1345) * 1.6, 134 + 236 * 1.6 - 180], 1, 2.8); },
    },
    dialog: {
      html: `${win('consent', { x: OX, y: 90, w: 1600, h: 880, scale: K })}${cursorHtml}`,
      update(el, s) {
        const z = ease(span(s.local, 0.3, 2.2)), img = el.querySelector('.window__shot');
        img.style.transformOrigin = '0 0';
        img.style.transform = `translate(${-559 * z}px, ${-369 * z}px) scale(${1 + z * 0.7})`;
        cursor(el, s.local, [1700, 980], [1150, 736], 8, 10);
      },
    },
    promise: {
      html: `<div class="block" style="left:140px;top:150px">
          <div class="kicker rise" data-at="0.3">What agents can do</div>
          <h2 class="headline headline--md rise" data-at="0.6">Their own folder.<br><span class="accent">Your</span> keys stay here.</h2>
        </div>
        <div class="card rise" data-at="1.6" style="left:140px;top:560px;width:500px"><div class="card__title">Job folder</div><div class="card__text">Read, change and run commands only there</div></div>
        <div class="card rise" data-at="4" style="left:690px;top:560px;width:500px"><div class="card__title">Keys and tokens</div><div class="card__text">Never leave this computer</div></div>
        <div class="card rise" data-at="6.6" style="left:1240px;top:560px;width:500px"><div class="card__title">Pause</div><div class="card__text">At any time; a running job finishes</div></div>`,
      world(w, s) {
        // A vault around the computer's keys.
        w.slots.visible = true; w.slots.position.set(6.4, 2.6, -3); w.slots.scale.setScalar(1.1); w.slots.rotation.y = s.t * 0.4;
        w.slots.children.forEach((b, i) => { b.material.opacity = easeOut(span(s.local, 3.6 + i * 0.3, 4.2 + i * 0.3)); });
      },
    },
    process: {
      html: `<div class="block" style="left:1280px;top:320px">
          <div class="kicker rise" data-at="0.3">Runs as you</div>
          <h2 class="headline headline--md rise" data-at="0.6">No shell.<br><span class="accent">No elevation.</span></h2>
        </div>
        ${codeWin('backend/src/Tutti.Node/Adapters/ProcessRunner.cs', `<span class="code__c">/// How a child starts: directly (no shell), as the node's own user</span>
<span class="code__c">/// — no UserName, no elevation Verb such as runas (L2-049 AC3)</span>
<span class="code__k">public static</span> ProcessStartInfo StartInfo(ProcessSpec spec)
{
    <span class="code__k">var</span> info = <span class="code__k">new</span> ProcessStartInfo(spec.FileName)
    {
        <span class="code__mark">UseShellExecute = <span class="code__k">false</span>,</span>
        RedirectStandardOutput = <span class="code__k">true</span>,
        RedirectStandardError = <span class="code__k">true</span>,
        CreateNoWindow = <span class="code__k">true</span>,
        ...`, 0.2, 'left:110px;top:220px;width:1120px')}`,
      update(el, s) { typeCode(el, s.local, 0.5, 8); },
    },
    close: {
      html: `<div class="block" style="left:0;right:0;top:640px;text-align:center">
          <div class="kicker rise" data-at="0.6">Journey 6 · complete</div>
          <h2 class="headline headline--md rise" data-at="1">Your computer, your <span class="accent">consent</span></h2>
        </div>`,
      world(w, s) {
        ring(w, { y: 2.2, scale: 0.9, spin: s.t * 0.5, tilt: 0.2 });
        w.nodes[0].scale.setScalar(1 + 0.25 * easeOut(span(s.local, 1, 2)));
      },
    },
  },
});
