// J08 · Run a job on a free computer. Scenes are keyed to narration.json; see docs/video/README.md.
import { film, cursor, cursorHtml, typeCode, ease, easeOut, span, lerp } from '../assets/film-runtime.js';

const S = window.FILM_SHOTS;
const K = 0.833, OX = 160, OY = 134;
const win = (shot, { scale = K, tx = 0, ty = 0, at = 0.1 } = {}) =>
  `<div class="window" data-at="${at}" style="left:${OX}px;top:90px;width:1600px">
     <div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">tutti</span></div>
     <div class="window__view" style="height:880px"><img class="window__shot" src="shots/${shot}.png" style="width:${S[shot].width * scale}px;transform:translate(${tx}px,${ty}px)"></div>
   </div>`;
const codeWin = (title, body, at, style) =>
  `<div class="window" data-at="${at}" style="${style}"><div class="window__bar"><i class="window__dot"></i><i class="window__dot"></i><i class="window__dot"></i><span class="window__title">${title}</span></div><pre class="code">${body}</pre></div>`;
const ring = (w, { x = 0, y = 0, scale = 1, spin = 0, tilt = 0 }) => {
  w.ring.visible = true; w.ring.position.set(x, y, 0); w.ring.scale.setScalar(scale); w.ring.rotation.set(tilt, spin, 0);
};

film({
  scenes: {
    open: {
      html: `<div class="block" style="left:140px;top:340px">
          <div class="kicker rise" data-at="0.3">Journey 8</div>
          <h1 class="headline rise" data-at="0.6">Run a job on a<br><span class="accent">free computer</span></h1>
        </div>`,
      world(w, s) {
        ring(w, { x: 4.8, scale: 1.05, spin: s.t * 0.3, tilt: 0.35 });
        w.slots.visible = true; w.slots.scale.setScalar(0.3); w.slots.position.set(4.8, lerp(5, 0, easeOut(span(s.local, 2, 6))), 0.5);
        w.slots.children.forEach((b) => { b.material.opacity = 1; });
      },
    },
    queue: {
      html: `${win('newjob')}<div class="label rise" data-at="7" style="left:1250px;top:860px">Queue job</div>${cursorHtml}`,
      update(el, s) { cursor(el, s.local, [600, 400], [OX + 1224 * K, OY + 969 * K], 4, 7); },
    },
    claim: {
      html: `<div class="block" style="left:140px;top:300px;width:700px">
          <div class="kicker rise" data-at="0.3">Claim intent</div>
          <h2 class="headline headline--md rise" data-at="0.6">Announce,<br>then wait <span class="accent">300 ms</span></h2>
          <p class="lead rise" data-at="4">Only free computers with every required capability take part.</p>
        </div>`,
      world(w, s) {
        ring(w, { x: 4.6, scale: 1.1, spin: 0.2, tilt: 0.3 });
        w.ring.updateMatrixWorld(true);
        [1, 2, 3].forEach((i, k) => {
          const p = w.pulses[i], ph = (((s.local - 1.2 - k * 0.15) % 1.6) + 1.6) % 1.6 / 1.6;
          p.material.opacity = s.local > 1.2 ? (1 - ph) * 0.7 : 0; p.scale.setScalar(1 + ph * 2.2);
        });
        w.slots.visible = true; w.slots.scale.setScalar(0.3); w.slots.position.set(4.6, 0, 0.5);
        w.slots.children.forEach((b) => { b.material.opacity = 1; });
      },
    },
    winner: {
      html: `<div class="block" style="left:1240px;top:300px;width:620px">
          <div class="kicker rise" data-at="0.3">The winner</div>
          <h2 class="headline headline--md rise" data-at="0.6">Lowest<br><span class="accent">(HLC, node ID)</span></h2>
        </div>
        ${codeWin('backend/src/Tutti.Node/Worker/JobWorker.cs', `<span class="code__k">private</span> Guid Winner(JobState job, JobClaimIntent mine)
{
    <span class="code__k">var</span> oldest = HybridTimestamp.ToDateTime(mine.Timestamp) - StaleIntent;
    <span class="code__k">return</span> store.EventsFor(job.JobId).OfType&lt;JobClaimIntent&gt;()
        .Where(i =&gt; i.Timestamp &gt; job.UpdatedTimestamp &amp;&amp; i.At &gt;= oldest)
        .Append(mine)
        <span class="code__mark">.OrderBy(i =&gt; i.Timestamp).ThenBy(i =&gt; i.Node)</span>
        .First().Node;
}`, 0.2, 'left:90px;top:240px;width:1100px')}`,
      update(el, s) { typeCode(el, s.local, 0.5, 7); },
    },
    workspace: {
      html: `<div class="block" style="left:140px;top:200px">
          <div class="kicker rise" data-at="0.3">Isolated workspace</div>
          <h2 class="headline headline--md rise" data-at="0.6">One folder<br><span class="accent">per job</span></h2>
        </div>
        <div class="card rise" data-at="2" style="left:140px;top:580px;width:520px"><div class="card__title" style="font-family:var(--film-mono)">&lt;data&gt;/workspaces/&lt;jobId&gt;</div><div class="card__text">Deleted 24 h after the job finishes</div></div>
        <div class="card rise" data-at="4" style="left:700px;top:580px;width:520px"><div class="card__title">git clone</div><div class="card__text">At the requested ref, with your own credentials</div></div>
        <div class="card rise" data-at="7" style="left:1260px;top:580px;width:520px"><div class="card__title">Agent starts</div><div class="card__text">Prompt plus job ID, workspace and a summary rule</div></div>`,
      world(w, s) {
        w.slots.visible = true; w.slots.position.set(5.5, 2.6, -2); w.slots.scale.setScalar(0.9); w.slots.rotation.y = s.t * 0.4;
        w.slots.children.forEach((b, i) => { b.material.opacity = easeOut(span(s.local, 1 + i * 0.5, 1.6 + i * 0.5)); });
      },
    },
    result: {
      html: `${win('succeeded', { scale: 1.3, tx: -897 * 1.3 + 20, ty: -10 })}
        <div class="label rise" data-at="3" style="left:1100px;top:720px">exit code 0</div>
        <div class="label rise" data-at="8" style="left:1100px;top:800px">tutti/&lt;jobId&gt; branch</div>`,
    },
    close: {
      html: `<div class="block" style="left:0;right:0;top:640px;text-align:center">
          <div class="kicker rise" data-at="0.6">Journey 8 · complete</div>
          <h2 class="headline headline--md rise" data-at="1">Queue it anywhere. It runs <span class="accent">where there's room.</span></h2>
        </div>`,
      world(w, s) { ring(w, { y: 2.2, scale: 0.9, spin: s.t * 0.5, tilt: 0.2 }); },
    },
  },
});
