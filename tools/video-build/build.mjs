#!/usr/bin/env node
// Render a film from a video folder (slides.html, film.js, timing.js, NN-topic.mp3).
//
//   node tools/video-build/build.mjs docs/video/NN-topic --check              the schedule and how each line fits
//   node tools/video-build/build.mjs docs/video/NN-topic --frame 12.5 out.png one frame (film seconds)
//   node tools/video-build/build.mjs docs/video/NN-topic [--crf 24]           NN-topic.mp4 (1920×1080, 30 fps)
//
// Serves the repository over HTTP (the film loads Three.js as ES modules), seeks the deck frame by
// frame with window.seek and pipes the screenshots to ffmpeg with the MP3 that
// tools/video-audio/film_audio.py writes. Needs Playwright (root node_modules) and ffmpeg with
// libx264 (FFMPEG_PATH overrides). Standard: docs/video/README.md.
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import fs from 'node:fs';
import path from 'node:path';
import { serve, chromium } from './serve.mjs';

const FFMPEG = process.env.FFMPEG_PATH || 'ffmpeg';
const FPS = 30;
const args = process.argv.slice(2);
const flag = (n) => args.includes(n);
const CRF = flag('--crf') ? +args[args.indexOf('--crf') + 1] : 24;
const folder = path.resolve(args[0] ?? '');
const name = path.basename(folder);
if (!args[0] || !fs.existsSync(path.join(folder, 'slides.html'))) {
  console.error('usage: build.mjs <video folder> [--check | --frame <seconds> <png>] [--crf <n>]');
  process.exit(2);
}
const stamp = (t) => `${String(Math.floor(t / 60)).padStart(2, '0')}:${(t % 60).toFixed(2).padStart(5, '0')}`;

const server = await serve();
let browser;
async function open() {
  await browser?.close().catch(() => {});
  // WebGPU where the machine has it; otherwise Three.js falls back to its WebGL 2 backend.
  browser = await (await chromium()).launch({ args: ['--enable-unsafe-webgpu', '--enable-features=Vulkan', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, deviceScaleFactor: 1 });
  const failures = [];
  page.on('pageerror', (e) => failures.push(`script error: ${e.message}`));
  page.on('requestfailed', (r) => failures.push(`could not load ${r.url()}`));
  await page.goto(`${server.url(path.join(folder, 'slides.html'))}?render=1`, { waitUntil: 'load' });
  await page.waitForFunction(() => window.filmReady, null, { timeout: 60000 }).catch(() => {});
  if (!(await page.evaluate(() => typeof window.seek === 'function'))) throw new Error(['the film did not start', ...failures].join('\n  '));
  await page.evaluate(() => window.filmReady);
  failures.push(...(await page.evaluate(() => window.filmErrors ?? [])));
  if (failures.length) throw new Error(`the deck is not ready:\n  ${[...new Set(failures)].join('\n  ')}`);
  page.removeAllListeners('pageerror');
  page.on('pageerror', (e) => { console.error(`script error while drawing: ${e.message}`); process.exit(1); });
  return page;
}
const frame = async (page, t) => { await page.evaluate((s) => window.seek(s), t); return page; };

try {
  let page = await open();
  const film = await page.evaluate(() => ({ duration: window.filmDuration, timing: window.Film.timing, backend: window.Film.backend }));
  if (flag('--frame')) {
    const at = args.indexOf('--frame');
    const png = path.resolve(args[at + 2] ?? '');
    await frame(page, +args[at + 1]);
    await page.screenshot({ path: png });
    console.log(`wrote ${png} (film ${stamp(+args[at + 1])}, ${film.backend})`);
  } else if (flag('--check')) {
    const { timing } = film;
    console.log(`${name}: ${timing.bpm} BPM, bar ${timing.bar.toFixed(3)} s, voice ${timing.voice}, music ${timing.music ?? 'PENDING'}, renderer ${film.backend}`);
    for (const s of timing.scenes) {
      console.log(`${stamp(s.start)}  ${s.length.toFixed(2).padStart(6)} s  ${s.bars} bars  ${s.id}`);
      for (const l of timing.lines.filter((x) => x.scene === s.id)) console.log(`    ${stamp(l.start)}–${stamp(l.end)}  x${l.speed.toFixed(2)}  ${l.text}`);
    }
    console.log(`total ${film.duration.toFixed(2)} s, ${Math.round(film.duration * FPS)} frames at ${FPS} fps`);
  } else {
    const mp3 = path.join(folder, `${name}.mp3`);
    if (!fs.existsSync(mp3)) throw new Error(`${mp3} is missing: run tools/video-audio/film_audio.py first`);
    const mp4 = path.join(folder, `${name}.mp4`);
    const partial = path.join(folder, `${name}.partial.mp4`);
    const ffmpeg = spawn(FFMPEG, ['-y', '-loglevel', 'error', '-f', 'image2pipe', '-c:v', 'mjpeg', '-framerate', String(FPS), '-i', 'pipe:0',
      '-i', mp3, '-map', '0:v', '-map', '1:a', '-c:v', 'libx264', '-preset', 'slow', '-crf', String(CRF), '-pix_fmt', 'yuv420p',
      '-c:a', 'aac', '-b:a', '192k', '-movflags', '+faststart', '-t', String(film.duration), partial], { stdio: ['pipe', 'inherit', 'inherit'] });
    let ended = null;
    ffmpeg.on('close', (c) => { ended = c; });
    ffmpeg.stdin.on('error', () => {});
    const frames = Math.round(film.duration * FPS);
    console.log(`rendering ${frames} frames with ${film.backend}`);
    for (let i = 0, retries = 0; i < frames; i++) {
      if (ended !== null) throw new Error(`ffmpeg stopped early (exit ${ended})`);
      let jpeg;
      try {
        if (i && i % 600 === 0) page = await open();
        await frame(page, i / FPS);
        jpeg = await page.screenshot({ type: 'jpeg', quality: 95 });
      } catch (e) {
        if (++retries > 20) throw e;
        console.log(`frame ${i}: the browser stopped (${String(e.message).slice(0, 80)}); reopening`);
        page = await open(); i--; continue;
      }
      if (!ffmpeg.stdin.write(jpeg)) await once(ffmpeg.stdin, 'drain');
      if (i % 300 === 0) console.log(`frame ${i}/${frames}`);
    }
    ffmpeg.stdin.end();
    if (ended === null) await once(ffmpeg, 'close');
    if (ended !== 0) throw new Error(`ffmpeg failed (exit ${ended})`);
    fs.renameSync(partial, mp4);
    console.log(`wrote ${mp4} (${(fs.statSync(mp4).size / 1e6).toFixed(1)} MB)`);
  }
} catch (e) {
  console.error(`build: ${e.message}`);
  process.exitCode = 1;
} finally {
  await browser?.close().catch(() => {});
  server.close();
}
