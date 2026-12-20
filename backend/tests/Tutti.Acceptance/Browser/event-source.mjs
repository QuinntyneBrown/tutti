// Traces to: L2-072 AC4
// Opens a page at the node's own origin in headless Chromium, follows one job's stream with EventSource and reports
// to the test on stdout, one JSON object per line: { type: 'open' | 'lines' | 'done', ... }.
// Arguments: the frontend's package.json (to find Playwright), the node's origin, and the stream's path.
import { createRequire } from 'node:module';

const [packageJson, origin, path] = process.argv.slice(2);
const { chromium } = createRequire(packageJson)('@playwright/test');
const report = (message) => process.stdout.write(`${JSON.stringify(message)}\n`);

const browser = await chromium.launch();
try {
  const page = await browser.newPage();
  await page.exposeFunction('report', report);
  await page.goto(`${origin}/`);
  const result = await page.evaluate(
    (streamPath) =>
      new Promise((resolve) => {
        const lines = [];
        let opens = 0;
        let resets = 0;
        const source = new EventSource(streamPath);
        source.addEventListener('open', () => {
          opens += 1;
          window.report({ type: 'open', count: opens });
        });
        source.addEventListener('output', (event) => {
          lines.push(JSON.parse(event.data).line);
          window.report({ type: 'lines', count: lines.length });
        });
        source.addEventListener('reset', () => {
          resets += 1;
        });
        source.addEventListener('end', () => {
          source.close();
          resolve({ lines, opens, resets });
        });
      }),
    path,
  );
  report({ type: 'done', ...result });
} finally {
  await browser.close();
}
