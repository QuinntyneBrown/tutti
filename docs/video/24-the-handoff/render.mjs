// Deterministic scene review and frame capture. Screen exports stay in the ignored cache.
import { serve, chromium } from '../../../tools/video-build/serve.mjs';
import { join } from 'node:path';
import { mkdirSync, writeFileSync, existsSync } from 'node:fs';
import { cache } from './voice.mjs';

const args = process.argv.slice(2);
const value = (key, fallback) => (args.includes(key) ? args[args.indexOf(key) + 1] : fallback);
const video = args.includes('--frames');
const full = args.includes('--masters');
const dir = join(cache, value('--dir', !video ? 'proof' : full ? 'frames' : 'proxy-frames'));
const width = Number(value('--width', '1920'));
const stamps = value('--at', '').split(',').filter(Boolean).map(Number);
const start = Number(value('--from', '0')),
  end = Number(value('--to', '5400'));
if (video && (!Number.isInteger(start) || !Number.isInteger(end) || start < 0 || start >= end || end > 5400))
  throw Error('Use a nonempty frame range inside 0..5400 (exclusive end).');
if (!Number.isFinite(width) || width <= 0) throw Error('Expected a positive image width.');
if (
  video &&
  dir === join(cache, 'frames') &&
  (!full || width !== 1920 || args.includes('--tail') || args.includes('--poster'))
)
  throw Error('Only full-resolution animation belongs in frames. Pass --dir for previews.');
const file = (n) => join(dir, String(n).padStart(5, '0') + '.png');
const server = await serve();
const browser = await (await chromium()).launch({ args: ['--font-render-hinting=none'] });
try {
  mkdirSync(dir, { recursive: true });
  let pending = video
    ? Array.from({ length: end - start }, (_, i) => start + i).filter((i) => !existsSync(file(i)))
    : [];
  async function capture(index) {
    const page = await browser.newPage({
      viewport: { width: 1920, height: 1080 },
      deviceScaleFactor: width / 1920,
    });
    const errors = [];
    page.on('pageerror', (e) => errors.push(e.message));
    page.on('response', (r) => {
      if (r.status() >= 400) errors.push(r.status() + ' ' + r.url());
    });
    await page.goto(
      server.url(join(import.meta.dirname, 'slides.html')) +
        '?render=1' +
        (full ? '&masters' : '') +
        (args.includes('--poster') ? '&poster' : '') +
        (args.includes('--tail') ? '&tail=' + value('--tail', '1') : ''),
    );
    await page.waitForFunction(() => window.filmReady !== undefined);
    await page.evaluate(() => window.filmReady);
    const scenes = await page.evaluate(() => window.Film.timing.scenes);
    if (!video) {
      const times = stamps.length ? stamps : scenes.map((s) => s.start + s.length / 2);
      pending = times.map((t) => Math.round(t * 30));
    }
    while (pending.length) {
      const n = pending.shift();
      const name = file(n);
      await page.evaluate((t) => window.seek(t), n / 30);
      if (errors.length) throw Error(errors.join('\n'));
      const buffer = await page.screenshot({ animations: 'disabled', caret: 'hide' });
      writeFileSync(name, buffer);
      if (!video || n % 90 === 0) console.log('Camera', index, 'frame', n, (n / 30).toFixed(2) + 's');
    }
    if (errors.length) throw Error(errors.join('\n'));
  }
  await Promise.all(Array.from({ length: video ? Number(value('--jobs', 2)) : 1 }, (_, i) => capture(i)));
} finally {
  await browser.close();
  server.close();
}
