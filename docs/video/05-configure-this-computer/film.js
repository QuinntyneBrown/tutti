// J05 · Configure this computer. Scenes are keyed to narration.json; see docs/video/README.md.
import { film, cursor, cursorHtml, typeCode, ease, easeOut, span, lerp } from '../assets/film-runtime.js';

const S = window.FILM_SHOTS;
const SC = 1.6, WX = 140, VY = 134, DX = 1345; // the drawer, enlarged, in a 1000×880 window
const drawer = (at = 0.1) =>
  `<div class="window" data-at="${at}" style="left:${WX}px;top:90px;width:1000px">
     <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">tutti · Settings</span></div>
     <div class="window__view" style="height:880px"><img class="window__shot" src="shots/settings.png" style="width:${S.settings.width * SC}px"></div>
   </div>`;
/** Scroll the drawer so css y `fy` of the shot sits 300 px into the view; returns a mapper to screen px. */
function focus(el, fy) {
  el.querySelector('.window__shot').style.transform = `translate(${-DX * SC}px, ${-(fy * SC - 300)}px)`;
  return (x, y) => [WX + (x - DX) * SC, VY + y * SC - (fy * SC - 300)];
}
const side = (kicker, head, lead = '', at = 0.4) => `<div class="block" style="left:1240px;top:330px;width:620px">
    <div class="kicker rise" data-at="${at}">${kicker}</div>
    <h2 class="headline headline--md rise" data-at="${at + 0.3}">${head}</h2>
    ${lead ? `<p class="lead rise" data-at="${at + 3}">${lead}</p>` : ''}</div>`;
const codeWin = (title, body, at, style) =>
  `<div class="window" data-at="${at}" style="${style}"><div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${title}</span></div><pre class="code">${body}</pre></div>`;

film({
  scenes: {
    open: {
      html: `<div class="block" style="left:140px;top:340px">
          <div class="kicker rise" data-at="0.3">Journey 5</div>
          <h1 class="headline rise" data-at="0.6">Configure<br><span class="accent">this computer</span></h1>
        </div>`,
      world(w, s) {
        // This computer, alone and large, turning slowly.
        w.ring.visible = true; w.ring.position.set(4.8, 0, 0); w.ring.rotation.set(0.3, s.t * 0.3, 0);
        w.nodes.forEach((n, i) => { n.scale.setScalar(i === 0 ? 2.2 : 0.5); });
      },
    },
    name: {
      html: `${drawer()}${side('Computer name', '1 to <span class="accent">64</span> characters', 'Peers see it within 3 s.')}${cursorHtml}`,
      update(el, s) { const at = focus(el, 100); cursor(el, s.local, [900, 900], at(1500, 195), 1, 3); },
    },
    accept: {
      html: `${drawer()}${side('Accepting and slots', 'Pause, or run<br><span class="accent">1 to 8</span> at once')}${cursorHtml}`,
      update(el, s) {
        const at = focus(el, 300);
        cursor(el, s.local, [900, 900], at(1858, 236), 0.8, 2.6);
        if (s.local > 4) cursor(el, s.local, at(1858, 236), at(1478, 346), 4.2, 6.2);
      },
      world(w, s) {
        w.slots.visible = true; w.slots.position.set(7.6, -3.2, -2); w.slots.rotation.y = s.t * 0.5;
        w.slots.children.forEach((b, i) => { b.material.opacity = easeOut(span(s.local, 4 + i * 0.4, 4.6 + i * 0.4)); });
      },
    },
    kinds: {
      html: `${drawer()}${side('Kinds and labels', 'Jobs can <span class="accent">require</span> a label')}
        <div class="label rise" data-at="5" style="left:1240px;top:640px">label:large-disk</div>${cursorHtml}`,
      update(el, s) {
        const at = focus(el, 490);
        cursor(el, s.local, [900, 950], at(1500, 451), 0.8, 2.6);
        if (s.local > 3.6) cursor(el, s.local, at(1500, 451), at(1450, 535), 3.8, 5.4);
      },
    },
    caps: {
      html: `${side('Capabilities', 'Found<br><span class="accent">automatically</span>', '', 0.3).replace('top:330px', 'top:200px')}
        <div class="block" style="left:1240px;top:520px;font-family:var(--film-mono);font-size:30px;line-height:1.9">
          <div class="rise" data-at="3">os:windows</div><div class="rise accent" data-at="4">agent:claude</div>
          <div class="rise" data-at="5">tool:git · tool:dotnet · tool:node</div><div class="rise" data-at="6.5">label:large-disk</div>
        </div>
        ${codeWin('backend/src/Tutti.Node/Settings/NodeSettings.cs', `<span class="code__k">public static readonly string</span>[] Tools = [<span class="code__s">"git"</span>, <span class="code__s">"dotnet"</span>, <span class="code__s">"node"</span>];

<span class="code__k">public</span> IReadOnlyList&lt;<span class="code__k">string</span>&gt; All =&gt;
[
    OperatingSystemCapability,
    .. agents.Capabilities,
    <span class="code__mark">.. Tools.Where(OnPath).Select(t =&gt; <span class="code__s">$"tool:{t}"</span>),</span>
    .. settings.Current.Labels.Select(l =&gt; <span class="code__s">$"label:{l}"</span>),
];`, 0.2, 'left:110px;top:220px;width:1060px')}`,
      update(el, s) { typeCode(el, s.local, 0.5, 7); },
      world(w, s) { w.ico.visible = true; w.ico.material.opacity = 0.35; w.ico.position.set(7.4, -3.6, -4); w.ico.scale.setScalar(0.7); w.ico.rotation.set(s.t * 0.4, s.t * 0.6, 0); },
    },
    agent: {
      html: `${drawer()}${side('The agent', 'Installed,<br><span class="accent">version, path</span>', 'Probed at start-up and every 10 minutes.')}${cursorHtml}`,
      update(el, s) { const at = focus(el, 640); cursor(el, s.local, [900, 950], at(1825, 665), 4, 6); },
    },
    close: {
      html: `<div class="block" style="left:0;right:0;top:640px;text-align:center">
          <div class="kicker rise" data-at="0.6">Journey 5 · complete</div>
          <h2 class="headline headline--md rise" data-at="1">The factory knows what <span class="accent">this computer</span> can do</h2>
        </div>`,
      world(w, s) {
        w.ring.visible = true; w.ring.position.set(0, 2.2, 0); w.ring.scale.setScalar(0.9); w.ring.rotation.set(0.2, s.t * 0.5, 0);
        w.pulses.forEach((p, i) => { const ph = ((s.local + i * 0.4) % 2) / 2; p.material.opacity = (1 - ph) * 0.6; p.scale.setScalar(1 + ph * 2); });
      },
    },
  },
});
