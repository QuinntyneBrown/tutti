// Traces to: L2-088 (AC1-AC4: the web app example in a real browser)
// Serves docs/client-api/examples/web/ from a local origin and uses it in headless Chromium as a person would, against
// Tutti behind its gateway. Talks to the test one JSON object per line on stdout, and waits for a word on stdin:
//   { type: 'ready', origin }  the page is served; the test allows `origin` on the token, then writes "go"
//   { type: 'line1' }          the job's first line is on the page; the test cuts the stream and lets the job go on, then writes "go"
//   { type: 'done', ... }      the job ended: its lines, output and status as the page shows them
//   { type: 'reloaded', jobs } the list after a reload
//   { type: 'a11y', results }  sideways scrolling, axe and the keyboard at 320 px, 375 px and desktop, dark and light;
//                              the test stops Tutti accepting jobs, then writes "go"
//   { type: 'cancelled', status }
// Arguments: the frontend's package.json (to find Playwright and axe), the example's folder and Tutti's address. The
// token comes in TUTTI_TOKEN. Tutti's certificate comes from a test authority, so the browser is told to accept it.
import { createRequire } from 'node:module';
import { readFile } from 'node:fs/promises';
import http from 'node:http';
import path from 'node:path';
import readline from 'node:readline';

const [packageJson, folder, tutti] = process.argv.slice(2);
const token = process.env.TUTTI_TOKEN;
const require = createRequire(packageJson);
const { chromium } = require('@playwright/test');
const { default: AxeBuilder } = require('@axe-core/playwright');
const report = (message) => process.stdout.write(`${JSON.stringify(message)}\n`);
const input = readline.createInterface({ input: process.stdin });
const lines = input[Symbol.asyncIterator]();
const go = async () => {
  for (;;) {
    const { value, done } = await lines.next();
    if (done) throw new Error('The test closed standard input.');
    if (value.trim() === 'go') return;
  }
};

const types = { '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8', '.js': 'text/javascript; charset=utf-8' };
const server = http.createServer(async (req, res) => {
  const name = new URL(req.url, 'http://example').pathname.replace(/^\/$/, '/index.html');
  const file = path.join(folder, path.normalize(name));
  if (!file.startsWith(folder)) return res.writeHead(403).end();
  try {
    const body = await readFile(file);
    res.writeHead(200, { 'Content-Type': types[path.extname(file)] ?? 'application/octet-stream' });
    res.end(body);
  } catch {
    res.writeHead(404).end();
  }
});
await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
const origin = `http://127.0.0.1:${server.address().port}`;

/** Violations axe rates serious or critical, as in the app's own accessibility test (L2-056). */
async function seriousViolations(page) {
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze();
  return results.violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .map((v) => `${v.id} (${v.impact}): ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`);
}

/** The visible, enabled controls that Tab never reaches, starting from the first one. */
async function unreachable(page) {
  const count = await page.evaluate(() => {
    const controls = [...document.querySelectorAll('a[href], button, input, textarea, select, [tabindex]:not([tabindex="-1"])')]
      .filter((e) => !e.disabled && e.getClientRects().length > 0);
    document.querySelectorAll('[data-k]').forEach((e) => delete e.dataset.k);
    controls.forEach((e, i) => { e.dataset.k = String(i); });
    return controls.length;
  });
  const reached = new Set();
  await page.focus('[data-k="0"]');
  reached.add('0');
  for (let i = 0; i < count + 3; i++) {
    await page.keyboard.press('Tab');
    const k = await page.evaluate(() => document.activeElement?.dataset?.k);
    if (k !== undefined) reached.add(k);
  }
  return [...Array(count).keys()].map(String).filter((k) => !reached.has(k))
    .map((k) => `control ${k} of ${count}`);
}

const browser = await chromium.launch();
try {
  report({ type: 'ready', origin });
  await go();

  const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 375, height: 740 } });
  const page = await context.newPage();
  page.on('pageerror', (error) => process.stderr.write(`page error: ${error.message}\n`));
  await page.goto(`${origin}/`);

  // Connect, send, and follow the job live (AC1).
  await page.getByLabel("Tutti's address").fill(tutti);
  await page.getByLabel('Token').fill(token);
  await page.getByRole('button', { name: 'Connect' }).click();
  await page.getByText('Signed in as Phone app').waitFor();
  await page.getByLabel('Prompt').fill('Print three lines');
  await page.getByRole('button', { name: 'Send' }).click();
  await page.locator('.job__line', { hasText: 'line 1' }).waitFor();
  report({ type: 'line1' });
  await go();

  // The stream was cut: the browser connects again by itself, and every line shows once (AC3).
  await page.locator('.job__status', { hasText: 'Succeeded' }).waitFor({ timeout: 30_000 });
  await page.locator('.job__result').waitFor();
  report({
    type: 'done',
    lines: await page.locator('.job__line').allTextContents(),
    result: (await page.locator('.job__result').textContent()).trim(),
    status: (await page.locator('.job__status').textContent()).trim(),
  });

  // After a reload, the page finds its jobs again (AC2).
  await page.reload();
  await page.getByText('Signed in as Phone app').waitFor();
  await page.locator('.jobs__item').first().waitFor();
  const jobs = [];
  for (const item of await page.locator('.jobs__item').all()) {
    jobs.push({
      title: (await item.locator('.jobs__title').textContent()).trim(),
      status: (await item.locator('.jobs__status').textContent()).trim(),
    });
  }
  report({ type: 'reloaded', jobs });

  // Small screens, axe and the keyboard, with the job open (AC4).
  await page.locator('.jobs__open').first().click();
  await page.locator('.job__result').waitFor();
  const results = [];
  for (const scheme of ['dark', 'light']) {
    await page.emulateMedia({ colorScheme: scheme });
    for (const width of [320, 375, 1280]) {
      await page.setViewportSize({ width, height: 800 });
      results.push({
        width,
        scheme,
        sideways: await page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth),
        violations: await seriousViolations(page),
        unreachable: await unreachable(page),
      });
    }
  }
  report({ type: 'a11y', results });
  await go();

  // Cancel a job that waits in the queue.
  await page.getByLabel('Prompt').fill('Wait for me');
  await page.getByRole('button', { name: 'Send' }).click();
  await page.locator('.job__title', { hasText: 'Wait for me' }).waitFor();
  await page.locator('.job__status', { hasText: 'Queued' }).waitFor();
  await page.getByRole('button', { name: 'Cancel job' }).click();
  await page.locator('.job__status', { hasText: 'Cancelled' }).waitFor();
  report({ type: 'cancelled', status: (await page.locator('.job__status').textContent()).trim() });
  await context.close();
} finally {
  await browser.close();
  input.close(); // or standard input keeps Node running
  process.stdin.destroy();
  server.closeAllConnections();
  server.close();
}
