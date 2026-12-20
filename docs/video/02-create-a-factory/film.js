// J02 · Create a factory. Scenes are keyed to narration.json; see docs/video/README.md.
import { film, cursor, cursorHtml, typeCode, ease, easeOut, span, lerp } from '../assets/film-runtime.js';

const S = window.FILM_SHOTS;
const win = (shot, { x, y, w, h, scale = 1, title = 'tutti', at = 0.1, cls = '' }) =>
  `<div class="window ${cls}" data-at="${at}" style="left:${x}px;top:${y}px;width:${w}px">
     <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${title}</span></div>
     <div class="window__view" style="height:${h}px"><img class="window__shot" src="shots/${shot}.png" style="width:${S[shot].width * scale}px"></div>
   </div>`;
const codeWin = (title, body, at, style) =>
  `<div class="window" data-at="${at}" style="${style}"><div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${title}</span></div><pre class="code">${body}</pre></div>`;
const ring = (w, { x = 0, y = 0, scale = 1, spin = 0, tilt = 0 }) => {
  w.ring.visible = true; w.ring.position.set(x, y, 0); w.ring.scale.setScalar(scale); w.ring.rotation.set(tilt, spin, 0);
};
/** Zoom a window's screenshot: scale z around a focus point (css px of the shot). */
const zoom = (img, z, fx, fy, scale) => { img.style.transform = `translate(${-fx * scale * (z - 1)}px, ${-fy * scale * (z - 1)}px) scale(${z})`; };

film({
  scenes: {
    open: {
      html: `<div class="block" style="left:140px;top:340px">
          <div class="kicker rise" data-at="0.3">Journey 2</div>
          <h1 class="headline rise" data-at="0.6">Create a<br><span class="accent">factory</span></h1>
          <p class="lead rise" data-at="1.6">One computer, one name, one join code.</p>
        </div>`,
      world(w, s) {
        ring(w, { x: 4.6, scale: 1.05, spin: s.t * 0.3, tilt: 0.35 });
        // Only this computer exists at first; the other places on the ring wait for peers.
        w.nodes.forEach((n, i) => { n.scale.setScalar(i === 0 ? 1 + 0.1 * Math.sin(s.local * 4) : 0.35 * easeOut(span(s.local, 3 + i * 0.5, 4 + i * 0.5))); });
      },
    },
    welcome: {
      html: `${win('welcome', { x: 160, y: 90, w: 1600, h: 880, scale: 0.833 })}
        ${win('create', { x: 160, y: 90, w: 1600, h: 880, scale: 0.833, at: 4.4 })}
        <div class="label rise" data-at="6.4" style="left:1180px;top:560px">Studio</div>
        ${cursorHtml}`,
      update(el, s) {
        const k = 0.833, off = [160, 134];
        cursor(el, s.local, [1300, 950], [off[0] + 630 * k, off[1] + 601 * k], 1.2, 3.6);
        if (s.local > 5) cursor(el, s.local, [off[0] + 630 * k, off[1] + 601 * k], [off[0] + 1130 * k, off[1] + 678 * k], 5.2, 8);
      },
    },
    invalid: {
      html: `${win('invalid', { x: 110, y: 120, w: 1100, h: 820, scale: 1.2 })}
        <div class="block" style="left:1300px;top:330px">
          <div class="kicker rise" data-at="0.4">The name</div>
          <h2 class="headline headline--md rise" data-at="0.8"><span class="accent">1 to 64</span><br>characters</h2>
          <p class="lead rise" data-at="4.5" style="max-width:520px">Empty or too long: nothing is created.</p>
        </div>`,
      update(el, s) {
        const img = el.querySelector('.window__shot');
        img.style.transform = `translate(${-660 * 1.2 + 120}px, ${-400 * 1.2 + 60}px)`;
        zoom.call(null, img, 1, 0, 0, 1);
        img.style.transform = `translate(${-560}px, ${-380}px)`;
      },
      world(w, s) { w.ico.visible = true; w.ico.material.opacity = 0.2; w.ico.position.set(7.5, -3, -4); w.ico.rotation.set(s.t * 0.2, s.t * 0.3, 0); },
    },
    secret: {
      html: `<div class="block" style="left:140px;top:150px">
          <div class="kicker rise" data-at="0.3">The secret</div>
          <h2 class="headline headline--md rise" data-at="0.6"><span class="accent">256 bits</span>,<br>truly random</h2>
        </div>
        ${codeWin('backend/src/Tutti.Node/Factory/FactoryService.cs', `<span class="code__c">// first 16 bytes of HKDF-SHA256(secret, "tutti-factory-id")</span>
<span class="code__k">public static</span> Guid DeriveId(ReadOnlySpan&lt;<span class="code__k">byte</span>&gt; secret)
{
    Span&lt;<span class="code__k">byte</span>&gt; id = <span class="code__k">stackalloc byte</span>[<span class="code__n">16</span>];
    <span class="code__mark">HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, id,
        salt: [], info: <span class="code__s">"tutti-factory-id"</span>u8);</span>
    <span class="code__k">return new</span> Guid(id);
}`, 3, 'left:140px;top:500px;width:1120px')}`,
      update(el, s) { typeCode(el, s.local, 3.4, 9); },
      world(w, s) {
        // 256 bits drawn as a spinning lattice that collapses into a key-shaped solid.
        w.ico.visible = true; w.ico.material.opacity = 0.85; w.ico.position.set(5.8, 1.4, 0);
        w.ico.scale.setScalar(lerp(1.6, 1, ease(span(s.local, 0, 4))));
        w.ico.rotation.set(s.t * 0.9, s.t * 1.2, 0);
        w.particles.rotation.y = s.t * 0.12;
      },
    },
    keychain: {
      html: `<div class="block" style="left:140px;top:250px">
          <div class="kicker rise" data-at="0.3">Where it lives</div>
          <h2 class="headline headline--md rise" data-at="0.6">Only in the<br><span class="accent">credential store</span></h2>
        </div>
        <div class="card rise" data-at="2.5" style="left:140px;top:600px;width:520px"><div class="card__title"><i class="card__dot" style="background:#3ec27a"></i>Keychain · Credential Manager</div><div class="card__text">macOS, Windows, Linux Secret Service</div></div>
        <div class="card rise" data-at="6.5" style="left:720px;top:600px;width:520px"><div class="card__title"><i class="card__dot" style="background:#55525e"></i>Never stored in</div><div class="card__text">the database · the logs · the config</div></div>`,
      world(w, s) {
        // A vault: the slot blocks stack shut around the secret.
        w.slots.visible = true; w.slots.position.set(6, -1.6, 0); w.slots.scale.setScalar(1.4); w.slots.rotation.y = s.t * 0.4;
        w.slots.children.forEach((b, i) => { b.material.opacity = easeOut(span(s.local, 0.3 + i * 0.35, 1 + i * 0.35)); b.position.y = i * lerp(1.4, 0.62, ease(span(s.local, 0.5, 3))); });
        w.ico.visible = true; w.ico.material.opacity = lerp(0.8, 0, span(s.local, 1, 3)); w.ico.position.set(6, -0.6, 0); w.ico.scale.setScalar(0.5); w.ico.rotation.set(s.t, s.t, 0);
      },
    },
    joincode: {
      html: `${win('settings', { x: 160, y: 90, w: 1600, h: 880, scale: 0.833 })}
        <div class="label rise" data-at="6" style="left:900px;top:520px">Share only with people you trust</div>
        ${cursorHtml}`,
      update(el, s) {
        const img = el.querySelector('.window__shot');
        const z = ease(span(s.local, 1, 3.2));
        img.style.transformOrigin = '0 0';
        img.style.transform = `translate(${-z * 1250}px, ${-z * 720}px) scale(${1 + z * 0.75})`;
        // Reveal sits at css (1762, 969) in the shot; after the zoom it is here:
        const k = 0.833 * 1.75, rx = 160 - 1250 + 1762 * k, ry = 134 - 720 + 969 * k;
        cursor(el, s.local, [900, 980], [rx, ry], 3.4, 5.2);
      },
    },
    api: {
      html: `<div class="block" style="left:1280px;top:330px">
          <div class="kicker rise" data-at="0.3">The API</div>
          <h2 class="headline headline--md rise" data-at="0.6">POST<br><span class="accent">/api/factory</span></h2>
        </div>
        ${codeWin('backend/src/Tutti.Node/Api/FactoryEndpoints.cs', `<span class="code__k">if</span> (name <span class="code__k">is null</span>) <span class="code__k">return</span> Results.ValidationProblem(errors, ...);  <span class="code__c">// 400</span>
...
<span class="code__k">if</span> (result.Conflict)
    <span class="code__k">return</span> Results.Problem(statusCode: <span class="code__n">409</span>,
        title: <span class="code__s">"Already in a factory"</span>, ...);
<span class="code__mark"><span class="code__k">return</span> Results.Created(<span class="code__s">"/api/factory"</span>, Describe(...));</span>  <span class="code__c">// 201</span>`, 0.2, 'left:110px;top:260px;width:1120px')}
        <div class="label rise" data-at="2" style="left:180px;top:760px;background:#3ec27a">201 Created</div>
        <div class="label rise" data-at="5.6" style="left:440px;top:760px;background:#d9a23a">409 Conflict</div>`,
      update(el, s) { typeCode(el, s.local, 0.5, 5); },
    },
    close: {
      html: `<div class="block" style="left:0;right:0;top:640px;text-align:center">
          <div class="kicker rise" data-at="0.6">Journey 2 · complete</div>
          <h2 class="headline headline--md rise" data-at="1">Next: computers <span class="accent">join</span> with the code</h2>
        </div>`,
      world(w, s) {
        ring(w, { y: 2.2, scale: 0.9, spin: s.t * 0.5, tilt: 0.2 });
        w.nodes.forEach((n, i) => { if (i) n.scale.setScalar(easeOut(span(s.local, 1.5 + i * 0.6, 2.2 + i * 0.6))); });
      },
    },
  },
});
