// The runtime every Tutti film shares: a Three.js scene (WebGPU, with Three.js's own WebGL 2
// fallback) behind HTML scenes, all drawn as a pure function of film time so the builder can seek
// any frame. Scenes change with swipe transitions on the bar grid from timing.js.
//
//   import { film } from '../assets/film-runtime.js';
//   film({ scenes: { id: { html, update(el, s), world(w, s) } } });
//
// s = { t (film s), local (s into the scene), p (0..1), length, bar, beat }.
// In the page: elements with data-at="seconds" rise in at that local time (data-out to leave).
import * as THREE from './vendor/three.webgpu.js';

const SWIPE = 0.7; // seconds a swipe takes
export const clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
export const ease = (x) => { x = clamp(x); return x < 0.5 ? 4 * x * x * x : 1 - (-2 * x + 2) ** 3 / 2; };
export const easeOut = (x) => 1 - (1 - clamp(x)) ** 3;
export const lerp = (a, b, x) => a + (b - a) * x;
export const span = (local, a, b) => clamp((local - a) / (b - a));

const SIGNAL = new THREE.Color('#e8432a');
const INK = new THREE.Color('#f6f3ee');

/** The shared 3D world: a particle field, the network ring, presence pulses and a few solids. */
function makeWorld() {
  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(42, 1920 / 1080, 0.1, 400);
  camera.position.set(0, 0, 16);
  scene.add(new THREE.AmbientLight(0xffffff, 0.7));
  const key = new THREE.PointLight(0xffffff, 300, 0, 2); key.position.set(6, 8, 12); scene.add(key);
  const rim = new THREE.PointLight(0xe8432a, 200, 0, 2); rim.position.set(-10, -4, 6); scene.add(rim);

  // Particles: a deterministic cloud (seeded), coloured from ink to signal.
  let seed = 7; const rnd = () => ((seed = (seed * 16807) % 2147483647) / 2147483647);
  const N = 5000, pos = new Float32Array(N * 3), col = new Float32Array(N * 3);
  for (let i = 0; i < N; i++) {
    const r = 14 + rnd() * 50, th = rnd() * Math.PI * 2, ph = Math.acos(2 * rnd() - 1);
    pos.set([r * Math.sin(ph) * Math.cos(th), r * Math.sin(ph) * Math.sin(th) * 0.6, r * Math.cos(ph) - 20], i * 3);
    const c = INK.clone().lerp(SIGNAL, rnd() < 0.22 ? 1 : rnd() * 0.15).multiplyScalar(0.35 + rnd() * 0.65);
    col.set([c.r, c.g, c.b], i * 3);
  }
  const pg = new THREE.BufferGeometry();
  pg.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  pg.setAttribute('color', new THREE.BufferAttribute(col, 3));
  const particles = new THREE.Points(pg, new THREE.PointsMaterial({ size: 0.16, vertexColors: true, transparent: true, opacity: 0.85, depthWrite: false }));
  scene.add(particles);

  // The network ring (the Tutti mark in 3D): five computers on one shared ring.
  const ring = new THREE.Group();
  const torus = new THREE.Mesh(new THREE.TorusGeometry(3, 0.07, 16, 160), new THREE.MeshStandardMaterial({ color: INK, roughness: 0.4, metalness: 0.2 }));
  ring.add(torus);
  const nodes = [];
  for (let k = 0; k < 5; k++) {
    const a = ((-90 + k * 72) * Math.PI) / 180;
    const m = new THREE.Mesh(new THREE.SphereGeometry(0.55, 48, 32), new THREE.MeshStandardMaterial({ color: SIGNAL, emissive: SIGNAL, emissiveIntensity: 0.25, roughness: 0.3, metalness: 0.1 }));
    m.position.set(3 * Math.cos(a), -3 * Math.sin(a), 0);
    m.userData.home = m.position.clone(); ring.add(m); nodes.push(m);
  }
  // Lines from this computer (node 0) to the peers running work.
  const links = [1, 2].map((k) => {
    const g = new THREE.BufferGeometry().setFromPoints([nodes[0].position, nodes[k].position]);
    const l = new THREE.Line(g, new THREE.LineBasicMaterial({ color: SIGNAL, transparent: true, opacity: 0 }));
    ring.add(l); return l;
  });
  // Presence pulses: an expanding halo around each node.
  const pulses = nodes.map((n) => {
    const p = new THREE.Mesh(new THREE.RingGeometry(0.62, 0.7, 64), new THREE.MeshBasicMaterial({ color: SIGNAL, transparent: true, opacity: 0, side: THREE.DoubleSide, depthWrite: false }));
    p.position.copy(n.position); ring.add(p); return p;
  });
  scene.add(ring);

  // Solids for illustrating points: a wire icosahedron and a stack of slot blocks.
  const ico = new THREE.Mesh(new THREE.IcosahedronGeometry(2.2, 1), new THREE.MeshBasicMaterial({ color: SIGNAL, wireframe: true, transparent: true, opacity: 0 }));
  scene.add(ico);
  const slots = new THREE.Group();
  for (let i = 0; i < 4; i++) {
    const b = new THREE.Mesh(new THREE.BoxGeometry(1.6, 0.5, 1.6), new THREE.MeshStandardMaterial({ color: i < 2 ? SIGNAL : INK, transparent: true, opacity: 0, roughness: 0.35 }));
    b.position.y = i * 0.62; slots.add(b);
  }
  scene.add(slots);

  return { THREE, scene, camera, particles, ring, torus, nodes, links, pulses, ico, slots };
}

/** Puts the world at rest before a scene poses it. */
function rest(w, t) {
  w.particles.rotation.set(0.05 * Math.sin(t * 0.1), t * 0.025, 0);
  w.particles.material.opacity = 0.85;
  w.ring.visible = false; w.ring.position.set(0, 0, 0); w.ring.rotation.set(0, 0, 0); w.ring.scale.setScalar(1);
  w.links.forEach((l) => { l.material.opacity = 0; });
  w.pulses.forEach((p) => { p.material.opacity = 0; });
  w.nodes.forEach((n) => { n.position.copy(n.userData.home); n.scale.setScalar(1); n.material.color.copy(SIGNAL); n.material.emissive.copy(SIGNAL); n.material.opacity = 1; n.material.transparent = false; });
  w.ico.material.opacity = 0; w.ico.visible = false;
  w.slots.visible = false;
  w.camera.position.set(Math.sin(t * 0.07) * 0.6, Math.cos(t * 0.05) * 0.3, 16);
  w.camera.lookAt(0, 0, 0);
}

const markSvg = `<svg class="stage__mark" viewBox="0 0 290 76" role="img" aria-label="Tutti"><svg x="0" y="2" width="72" height="72" viewBox="0 0 64 64"><circle cx="32" cy="32" r="20" fill="none" stroke="#f6f3ee" stroke-width="5"/><g fill="#e8432a" stroke="#0e0d12" stroke-width="3"><circle cx="32" cy="12" r="7.5"/><circle cx="51.02" cy="25.82" r="7.5"/><circle cx="43.76" cy="48.18" r="7.5"/><circle cx="20.24" cy="48.18" r="7.5"/><circle cx="12.98" cy="25.82" r="7.5"/></g></svg><svg x="96" y="0" width="194" height="76" viewBox="-4 12 186 76"><g fill="none" stroke="#f6f3ee" stroke-width="10" stroke-linecap="round"><path d="M10 22 V64 A16 16 0 0 0 26 80"/><path d="M2 40 H26"/><path d="M44 40 V60 A18 18 0 0 0 80 60"/><path d="M80 40 V80"/><path d="M102 22 V64 A16 16 0 0 0 118 80"/><path d="M136 22 V64 A16 16 0 0 0 152 80"/><path d="M94 40 H152"/><path d="M172 40 V80"/></g><circle cx="172" cy="23" r="7" fill="#e8432a"/></svg></svg>`;
export const mark = markSvg;

/** A click-through: moves .cursor from a to b over [t0,t1] and ripples at t1. */
export function cursor(el, local, a, b, t0, t1) {
  const c = el.querySelector('.cursor');
  if (!c) return;
  const x = ease(span(local, t0, t1));
  c.style.opacity = local < t0 - 0.4 ? 0 : 1;
  c.style.left = `${lerp(a[0], b[0], x)}px`; c.style.top = `${lerp(a[1], b[1], x)}px`;
  const r = span(local, t1, t1 + 0.6);
  const ripple = c.querySelector('.cursor__ripple');
  ripple.style.opacity = r > 0 && r < 1 ? 1 - r : 0;
  ripple.style.transform = `scale(${0.4 + r * 1.4})`;
}
export const cursorHtml = `<div class="cursor"><div class="cursor__ripple"></div><svg width="44" height="44" viewBox="0 0 24 24"><path d="M4 2 L4 20 L9 15 L12.5 22 L15.5 20.5 L12 14 L19 14 Z" fill="#fff" stroke="#0e0d12" stroke-width="1.4"/></svg></div>`;

/** Types a code block in over [t0,t1]: reveals its characters in order, keeping markup. */
export function typeCode(el, local, t0, t1) {
  const pre = el.querySelector('.code');
  if (!pre) return;
  pre._full ??= pre.innerHTML;
  const text = pre._full;
  const visible = Math.floor(pre._len ??= text.replace(/<[^>]+>/g, '').replace(/&[a-z]+;/g, 'x').length) * easeOut(span(local, t0, t1));
  let out = '', n = 0, i = 0;
  while (i < text.length && n < visible) {
    if (text[i] === '<') { const j = text.indexOf('>', i); out += text.slice(i, j + 1); i = j + 1; continue; }
    if (text[i] === '&') { const j = text.indexOf(';', i); out += text.slice(i, j + 1); i = j + 1; n++; continue; }
    out += text[i++]; n++;
  }
  const open = (out.match(/<span/g) || []).length - (out.match(/<\/span>/g) || []).length;
  pre.innerHTML = out + '</span>'.repeat(Math.max(0, open)) + (local < t1 + 0.4 ? '<span class="code__caret"></span>' : '');
}

export async function film(def) {
  const T = window.FILM_TIMING;
  window.filmErrors = [];
  const render = new URLSearchParams(location.search).has('render');
  const stage = document.createElement('div');
  stage.className = 'stage';
  document.body.append(stage);
  const canvasHost = document.createElement('div');
  stage.append(canvasHost);
  const els = T.scenes.map((s) => {
    const el = document.createElement('div');
    el.className = 'scene scene--hidden';
    el.dataset.scene = s.id;
    const d = def.scenes[s.id];
    if (!d) window.filmErrors.push(`film.js has no scene "${s.id}"`);
    el.innerHTML = d?.html ?? '';
    stage.append(el);
    return el;
  });
  stage.insertAdjacentHTML('beforeend', markSvg + '<div class="stage__progress"></div>');
  const progress = stage.querySelector('.stage__progress');

  const renderer = new THREE.WebGPURenderer({ antialias: true, alpha: true });
  renderer.setPixelRatio(1);
  renderer.setSize(1920, 1080);
  renderer.domElement.className = 'stage__canvas';
  canvasHost.append(renderer.domElement);
  await renderer.init();
  const backend = renderer.backend.isWebGPUBackend ? 'WebGPU' : 'WebGL 2 (WebGPU fallback)';
  const w = makeWorld();

  // Wait for every picture and the fonts: a frame is never drawn with something missing.
  await Promise.all([...stage.querySelectorAll('img')].map((img) => img.decode().catch(() => window.filmErrors.push(`could not load ${img.src}`))));
  await document.fonts.ready;

  function seek(t) {
    t = clamp(t, 0, T.duration - 1e-3);
    let i = T.scenes.findIndex((s) => t < s.start + s.length);
    if (i < 0) i = T.scenes.length - 1;
    rest(w, t);
    els.forEach((el) => { el.classList.add('scene--hidden'); });
    const pose = (k, extra) => {
      const s = T.scenes[k], el = els[k], d = def.scenes[s.id] ?? {};
      const local = t - s.start;
      const st = { t, local, p: clamp(local / s.length), length: s.length, bar: T.bar, beat: T.beat, ...extra };
      el.classList.remove('scene--hidden');
      for (const r of el.querySelectorAll('[data-at]')) {
        const at = +r.dataset.at, out = r.dataset.out ? +r.dataset.out : Infinity;
        const x = easeOut(span(local, at, at + 0.6)) * (out === Infinity ? 1 : 1 - easeOut(span(local, out, out + 0.4)));
        r.style.opacity = x;
        r.style.transform = `translateY(${(1 - x) * 40}px)`;
      }
      d.update?.(el, st);
      return { el, d, st };
    };
    const cur = pose(i);
    // The swipe: the new scene wipes in from the right with a slanted edge, pushing the old one left.
    const x = ease(span(cur.st.local, 0, SWIPE));
    if (i > 0 && x < 1) {
      const prev = pose(i - 1, { exiting: true });
      prev.el.style.transform = `translateX(${-x * 30}%)`;
      prev.el.style.filter = `brightness(${1 - x * 0.6})`;
      const edge = (1 - x) * 112;
      cur.el.style.clipPath = `polygon(${edge}% 0, 112% 0, 112% 100%, ${edge - 12}% 100%)`;
      cur.el.style.transform = `translateX(${(1 - x) * 12}%)`;
      if (x < 0.5) prev.d.world?.(w, prev.st); else cur.d.world?.(w, cur.st);
      // The particle field streaks sideways with the swipe.
      w.particles.position.x = -Math.sin(x * Math.PI) * 6;
    } else {
      cur.el.style.clipPath = ''; cur.el.style.transform = ''; cur.el.style.filter = '';
      w.particles.position.x = 0;
      cur.d.world?.(w, cur.st);
    }
    progress.style.width = `${(t / T.duration) * 100}%`;
    renderer.render(w.scene, w.camera);
  }

  window.seek = seek;
  window.filmDuration = T.duration;
  window.Film = { timing: T, backend };
  seek(0);
  window.filmReady = true;

  if (!render) {
    // In a browser: click to play with the soundtrack.
    const audio = new Audio(T.audio);
    const play = document.createElement('div');
    play.className = 'stage__play'; play.textContent = `▶ Play (${backend})`;
    stage.append(play);
    play.onclick = () => {
      play.remove(); audio.play();
      const tick = () => { seek(audio.currentTime); if (!audio.ended) requestAnimationFrame(tick); };
      requestAnimationFrame(tick);
    };
    const fit = () => { stage.style.transformOrigin = '0 0'; stage.style.transform = `scale(${Math.min(innerWidth / 1920, innerHeight / 1080)})`; };
    addEventListener('resize', fit); fit();
  }
}
