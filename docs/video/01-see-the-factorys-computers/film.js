// J13 · See the factory's computers. Scenes are keyed to narration.json; see docs/video/README.md.
import { film, cursor, cursorHtml, typeCode, ease, easeOut, span, lerp, mark } from '../assets/film-runtime.js';

const S = window.FILM_SHOTS;
/** A browser window showing a screenshot at `scale`, cropped to w×h at (x, y). */
const win = (shot, { x, y, w, h, scale = 1, title = 'tutti · Factory', cls = '', at = 0.1 }) =>
  `<div class="window ${cls}" data-at="${at}" style="left:${x}px;top:${y}px;width:${w}px">
     <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${title}</span></div>
     <div class="window__view" style="height:${h}px"><img class="window__shot" src="shots/${shot}.png" style="width:${S[shot].width * scale}px"></div>
   </div>`;
const code = (lines) => `<pre class="code">${lines}</pre>`;

/** Turns the 3D ring to face the viewer and fades the parts in. */
function ringPose(w, { x = 0, y = 0, z = 0, scale = 1, spin = 0, tilt = 0 }) {
  w.ring.visible = true;
  w.ring.position.set(x, y, z);
  w.ring.scale.setScalar(scale);
  w.ring.rotation.set(tilt, spin, 0);
}
const grey = (n, c) => { n.material.color.set(c); n.material.emissive.set(c); };

film({
  scenes: {
    open: {
      html: `<div class="block" style="left:140px;top:330px">
          <div class="kicker rise" data-at="0.3">Journey 13</div>
          <h1 class="headline rise" data-at="0.6">See the factory's<br><span class="accent">computers</span></h1>
          <p class="lead rise" data-at="1.4">This computer and every peer: on a ring, in a table, live.</p>
        </div>`,
      world(w, s) {
        const x = easeOut(span(s.local, 0, 2));
        ringPose(w, { x: 4.6, scale: lerp(0.2, 1.05, x), spin: s.t * 0.35, tilt: 0.35 });
        w.camera.position.z = lerp(22, 16, x);
      },
    },
    ring: {
      html: `<div class="block" style="left:1080px;top:300px">
          <div class="kicker rise" data-at="0.4">The network ring</div>
          <h2 class="headline headline--md rise" data-at="0.8">One node per<br><span class="accent">computer</span></h2>
          <div class="rise" data-at="3.4" style="margin-top:40px"><span class="stat">3</span><span class="stat__unit">jobs running</span></div>
          <p class="lead rise" data-at="6.5">Lines run from this computer to the peers running work.</p>
        </div>`,
      world(w, s) {
        ringPose(w, { x: -4.2, scale: 1.1, spin: Math.sin(s.local * 0.4) * 0.5, tilt: 0.15 });
        grey(w.nodes[3], '#d9a23a'); grey(w.nodes[4], '#55525e');
        w.nodes[0].scale.setScalar(1 + 0.12 * Math.sin(s.local * 4));
        w.links.forEach((l, i) => { l.material.opacity = easeOut(span(s.local, 6 + i * 0.6, 7 + i * 0.6)); });
      },
    },
    table: {
      html: `${win('computers', { x: 120, y: 110, w: 1000, h: 820, scale: 1.25, cls: 'rise' })}
        <div class="block" style="left:1220px;top:320px">
          <div class="kicker rise" data-at="0.4">The computers table</div>
          <h2 class="headline headline--md rise" data-at="0.8">Name, status,<br><span class="accent">work, slots</span></h2>
        </div>
        <div class="label rise" data-at="3.2" style="left:740px;top:180px">1/2 slots</div>
        ${cursorHtml}`,
      update(el, s) {
        const img = el.querySelector('.window__shot');
        const z = ease(span(s.local, 1.2, 3));
        img.style.transform = `translateY(${-z * 420}px)`;
        cursor(el, s.local, [700, 980], [330, 310], 2.6, 4.2);
        if (s.local > 5.5) cursor(el, s.local, [330, 310], [330, 700], 5.6, 9);
      },
      world(w, s) { w.ico.visible = true; w.ico.material.opacity = 0.18; w.ico.position.set(7, -2, -4); w.ico.rotation.set(s.t * 0.2, s.t * 0.3, 0); },
    },
    presence: {
      html: `<div class="block" style="left:140px;top:150px">
          <div class="kicker rise" data-at="0.3">Presence</div>
          <h2 class="headline headline--md rise" data-at="0.6">Heard every<br><span class="accent">two seconds</span></h2>
        </div>
        <div class="window rise" data-at="4" style="left:140px;top:560px;width:900px">
          <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">backend/src/Tutti.Node/Presence/Presence.cs</span></div>
          ${code(`<span class="code__k">public static readonly</span> TimeSpan SuspectAfter =
    TimeSpan.FromSeconds(<span class="code__n">7</span>);
<span class="code__k">public static readonly</span> TimeSpan OfflineAfter =
    TimeSpan.FromSeconds(<span class="code__n">15</span>);`)}
        </div>
        <div class="label rise" data-at="6.2" style="left:1180px;top:820px;background:#d9a23a">7 s · suspect</div>
        <div class="label rise" data-at="8.6" style="left:1460px;top:820px;background:#55525e">15 s · offline</div>`,
      update(el, s) { typeCode(el, s.local, 4.3, 7); },
      world(w, s) {
        ringPose(w, { x: 3.8, y: 0.8, scale: 1, spin: 0.2, tilt: 0.5 });
        w.pulses.forEach((p, i) => {
          const silent = i === 4 && s.local > 5.6;
          const ph = ((s.local + i * 0.37) % 2) / 2;
          p.material.opacity = silent ? 0 : (1 - ph) * 0.9;
          p.scale.setScalar(1 + ph * 2.4);
        });
        const fade = span(s.local, 5.6, 8.6);
        grey(w.nodes[4], fade < 0.5 ? '#d9a23a' : '#55525e');
        if (fade === 0) grey(w.nodes[4], '#e8432a');
      },
    },
    states: {
      html: `${win('computers-edge', { x: 110, y: 120, w: 900, h: 800, scale: 1.12, cls: 'rise' })}
        <div class="card rise" data-at="1.0" style="left:1150px;top:170px"><div class="card__title"><i class="card__dot" style="background:#55525e"></i>Offline</div><div class="card__text">Last seen 2 h ago</div></div>
        <div class="card rise" data-at="4.0" style="left:1250px;top:420px"><div class="card__title"><i class="card__dot" style="background:#d9a23a"></i>Paused</div><div class="card__text">Not taking new jobs</div></div>
        <div class="card rise" data-at="6.5" style="left:1150px;top:670px"><div class="card__title"><i class="card__dot" style="border:3px solid #d9a23a;box-sizing:border-box"></i>Incompatible</div><div class="card__text">Incompatible version 2 - update Tutti on this computer</div></div>`,
      update(el, s) {
        el.querySelector('.window__shot').style.transform = `translateY(${-ease(span(s.local, 5.5, 7.5)) * 340}px)`;
        el.querySelectorAll('.card').forEach((c, i) => { c.style.transform += ` perspective(900px) rotateY(${-12 + Math.sin(s.t + i) * 4}deg)`; });
      },
      world(w, s) {
        w.slots.visible = true; w.slots.position.set(7.5, -3.6, -3); w.slots.rotation.y = s.t * 0.5;
        w.slots.children.forEach((b, i) => { b.material.opacity = easeOut(span(s.local, 0.5 + i * 0.3, 1.2 + i * 0.3)); });
      },
    },
    code: {
      html: `<div class="block" style="left:1230px;top:330px">
          <div class="kicker rise" data-at="0.3">In the browser</div>
          <h2 class="headline headline--md rise" data-at="0.6">Live, without<br>a <span class="accent">reload</span></h2>
        </div>
        <div class="window rise" data-at="0.2" style="left:110px;top:170px;width:1040px">
          <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">frontend/…/core/peers-store.ts</span></div>
          ${code(`<span class="code__k">constructor</span>() {
  <span class="code__k">const</span> sub = inject(RealtimeEvents)
    .changes.pipe(filter((scopes) =&gt; <span class="code__mark">scopes.has(<span class="code__s">'peers'</span>)</span>))
    .subscribe(() =&gt; <span class="code__k">this</span>.load());
}

load(): <span class="code__k">void</span> {
  <span class="code__k">this</span>.http.get&lt;PeerInfo[]&gt;(<span class="code__s">'/api/peers'</span>).subscribe({
    next: (peers) =&gt; <span class="code__k">this</span>.peers.set(peers),
    error: () =&gt; <span class="code__k">undefined</span>,
  });
}`)}
        </div>`,
      update(el, s) { typeCode(el, s.local, 0.8, 7.5); },
      world(w, s) { w.ico.visible = true; w.ico.material.opacity = 0.45; w.ico.position.set(6.2, -2.4, 0); w.ico.scale.setScalar(0.8); w.ico.rotation.set(s.t * 0.4, s.t * 0.6, 0); },
    },
    click: {
      html: `${win('factory', { x: 160, y: 90, w: 1600, h: 880, scale: 0.82, cls: 'rise' })}
        <div class="label rise" data-at="5.2" style="left:640px;top:420px">Opens the job's detail</div>
        ${cursorHtml}`,
      update(el, s) {
        const z = ease(span(s.local, 1.2, 3.2));
        const img = el.querySelector('.window__shot');
        img.style.transformOrigin = '0 0';
        img.style.transform = `translate(${-z * 40}px, ${-z * 420}px) scale(${1 + z * 0.9})`;
        cursor(el, s.local, [1200, 900], [400, 516], 3, 4.6);
      },
    },
    close: {
      html: `<div class="block" style="left:0;right:0;top:640px;text-align:center">
          <div class="kicker rise" data-at="0.6">Journey 13 · complete</div>
          <h2 class="headline headline--md rise" data-at="1">A software factory of computers<br>on your <span class="accent">local network</span></h2>
        </div>`,
      world(w, s) {
        const x = easeOut(span(s.local, 0, 2));
        ringPose(w, { y: 2.2, scale: lerp(0.6, 0.9, x), spin: s.t * 0.5, tilt: 0.2 });
        w.camera.position.z = lerp(16, 18, span(s.local, 0, s.length));
      },
    },
  },
});
