// Traces to: L2-078 (AC1, AC2: a web app on another origin calls the node from a real browser)
// Serves two pages from two local origins, "app" and "other", and calls the node from each in headless Chromium, so
// the browser itself enforces CORS. Reports to the test on stdout, one JSON object per line:
//   { type: 'ready', app, other }  once the pages are served; the test then lists `app` on the token and writes "go";
//   { type: 'done', app: {...}, other: {...} }  what each page could do.
// Arguments: the frontend's package.json (to find Playwright) and the node's origin. The token comes in TUTTI_TOKEN.
import { createRequire } from 'node:module';
import http from 'node:http';
import readline from 'node:readline';

const [packageJson, node] = process.argv.slice(2);
const token = process.env.TUTTI_TOKEN;
const { chromium } = createRequire(packageJson)('@playwright/test');
const report = (message) => process.stdout.write(`${JSON.stringify(message)}\n`);

/** A static server for one page; the page itself does nothing until the browser evaluates the calls. */
const serve = () =>
  new Promise((resolve) => {
    const server = http.createServer((req, res) => {
      res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' });
      res.end('<!DOCTYPE html><title>Web app</title><p>A web app on another origin</p>');
    });
    server.listen(0, '127.0.0.1', () => resolve({ server, origin: `http://127.0.0.1:${server.address().port}` }));
  });

/** In the page: list the jobs, send one, and open its event stream, as a web app would. */
const calls = async ({ node, token }) => {
  const out = {};
  try {
    const list = await fetch(`${node}/api/jobs`, { headers: { Authorization: `Bearer ${token}` } });
    out.list = { status: list.status, count: (await list.json()).items.length };
  } catch (error) {
    out.list = { blocked: String(error) };
  }
  try {
    const sent = await fetch(`${node}/api/jobs`, {
      method: 'POST',
      headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' },
      body: JSON.stringify({ kind: 'implement', title: 'From the web app', prompt: 'Export the invoices from the web app' }),
    });
    const body = await sent.json();
    out.send = { status: sent.status, jobId: body.jobId, location: sent.headers.get('Location') };
    out.stream = await new Promise((resolve) => {
      const source = new EventSource(`${node}/api/jobs/${body.jobId}/events?access_token=${encodeURIComponent(token)}`);
      const done = (result) => {
        source.close();
        resolve(result);
      };
      source.addEventListener('open', () => done({ open: true }));
      source.addEventListener('error', () => done({ open: false }));
      setTimeout(() => done({ open: false, timeout: true }), 10_000);
    });
  } catch (error) {
    out.send = { blocked: String(error) };
  }
  return out;
};

const app = await serve();
const other = await serve();
const browser = await chromium.launch();
try {
  report({ type: 'ready', app: app.origin, other: other.origin });
  const lines = readline.createInterface({ input: process.stdin });
  for await (const line of lines) if (line.trim() === 'go') break;

  const results = {};
  for (const [name, site] of Object.entries({ app, other })) {
    const page = await browser.newPage();
    await page.goto(`${site.origin}/`);
    results[name] = await page.evaluate(calls, { node, token });
    // L2-078 AC7: exercise the limiter only on the disposable TestNode.
    if (name === 'app') {
      results.app.errors = await page.evaluate(async origin => {
        const checks = [];
        for (let i = 0; i < 11; i++) {
          const response = await fetch(origin + '/api/client', {
            headers: { Authorization: 'Bearer invalid-fixture' }, credentials: 'omit',
          });
          checks.push({ status: response.status, retry: Number(response.headers.get('Retry-After')) });
        }
        return checks;
      }, node);
    }
    await page.close();
  }
  report({ type: 'done', ...results });
} finally {
  await browser.close();
  app.server.close();
  other.server.close();
}
