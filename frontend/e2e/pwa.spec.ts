// Traces to: L2-266 (AC1, AC3, AC4, AC5, AC6, AC7, AC8): the installable app against a real, published node.
import AxeBuilder from '@axe-core/playwright';
import { expect, test as base } from '@playwright/test';
import { appendFile, readFile, writeFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import path from 'node:path';
import { AppShellPage } from './pages/app-shell';
import { OfflinePage } from './pages/offline-page';
import { TuttiNode } from './pages/tutti-node';

// One published node for the file. The other browser tests stub the API, so they block service workers; these need one.
const test = base.extend<object, { node: TuttiNode }>({
  node: [
    async ({}, use) => {
      const node = await TuttiNode.publish();
      try {
        await node.start();
        await use(node);
      } finally {
        await node.dispose();
      }
    },
    { scope: 'worker', timeout: 600_000 },
  ],
  baseURL: async ({ node }, use) => use(node.origin),
});

test.describe.configure({ mode: 'serial' });
test.use({ serviceWorkers: 'allow' });

test('the published node serves the manifest, real icons and the worker', async ({ page, request }) => {
  const response = await request.get('/manifest.webmanifest');
  expect(response.status()).toBe(200);
  expect(response.headers()['content-type']).toContain('application/manifest+json');
  expect(response.headers()['cache-control']).toBe('no-cache');
  const manifest = await response.json();
  expect(manifest).toMatchObject({
    name: 'Tutti',
    short_name: 'Tutti',
    id: '/',
    start_url: '/',
    scope: '/',
    display: 'standalone',
    theme_color: '#0e0d12',
    background_color: '#0e0d12',
  });
  const icons: { src: string; sizes: string; type: string; purpose?: string }[] = manifest.icons;
  expect(icons.map((i) => `${i.sizes} ${i.purpose ?? 'any'}`)).toEqual(
    expect.arrayContaining(['192x192 any', '512x512 any', '512x512 maskable']),
  );

  const app = new AppShellPage(page);
  await app.open();
  await expect(page.locator('link[rel="manifest"]')).toHaveAttribute('href', 'manifest.webmanifest');
  for (const icon of icons) {
    const image = await request.get(icon.src);
    expect(image.status()).toBe(200);
    expect(image.headers()['content-type']).toBe('image/png');
    const drawn = await page.evaluate(async (src) => {
      const picture = new Image();
      picture.src = src;
      await picture.decode();
      const { naturalWidth: width, naturalHeight: height } = picture;
      const context = new OffscreenCanvas(width, height).getContext('2d')!;
      context.drawImage(picture, 0, 0);
      const pixels = context.getImageData(0, 0, width, height).data;
      // The middle of the top edge is the icon's ground; anything else is the mark.
      const ground = [...pixels.slice((width / 2) * 4, (width / 2) * 4 + 4)];
      let reach = 0;
      let marked = 0;
      let clear = 0;
      for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
          const at = (y * width + x) * 4;
          if (pixels[at + 3] < 255) clear++;
          if (ground.every((v, i) => Math.abs(pixels[at + i] - v) < 8)) continue;
          if (pixels[at + 3] === 0) continue;
          marked++;
          reach = Math.max(reach, Math.hypot(x + 0.5 - width / 2, y + 0.5 - height / 2) / width);
        }
      }
      return { size: `${width}x${height}`, reach, marked, clear };
    }, icon.src);
    expect(drawn.size).toBe(icon.sizes);
    expect(drawn.marked).toBeGreaterThan(0);
    if (icon.purpose === 'maskable') {
      expect(drawn.clear, 'a maskable icon fills the square').toBe(0);
      expect(drawn.reach, 'the mark stays inside the central 80%').toBeLessThanOrEqual(0.4);
    }
  }

  const worker = await request.get('/sw.js');
  expect(worker.status()).toBe(200);
  expect(worker.headers()['content-type']).toContain('javascript');
  expect(worker.headers()['cache-control']).toBe('no-cache');
});

test('the worker registers, controls the page and passes the page through unchanged', async ({ page }) => {
  const app = new AppShellPage(page);
  const violations: string[] = [];
  page.on('console', (m) => {
    if (m.text().includes('Content Security Policy')) violations.push(m.text());
  });
  await app.open();
  expect(await app.controllingWorker()).toEqual({ script: '/sw.js', scope: '/', updateViaCache: 'none' });

  const nonces: string[] = [];
  for (let load = 0; load < 2; load++) {
    const response = (await page.reload())!;
    expect(response.fromServiceWorker()).toBe(true);
    expect(response.status()).toBe(200);
    expect(response.headers()['cache-control']).toBe('no-store');
    const csp = response.headers()['content-security-policy'];
    expect(csp).not.toMatch(/unsafe-inline|unsafe-eval/);
    const nonce = /'nonce-([^']+)'/.exec(csp)![1];
    expect((await response.text()).toLowerCase()).toContain(`ngcspnonce="${nonce.toLowerCase()}"`);
    nonces.push(nonce);
  }
  expect(nonces[0]).not.toBe(nonces[1]);
  await page.locator('app-root > *').first().waitFor();
  expect(violations).toEqual([]);
});

test('nothing under /api is intercepted, and nothing is stored', async ({ page }) => {
  const app = new AppShellPage(page);
  await app.open();
  await app.controllingWorker();

  const seen: { url: string; fromWorker: boolean }[] = [];
  page.on('response', (r) => seen.push({ url: new URL(r.url()).pathname, fromWorker: r.fromServiceWorker() }));
  await page.evaluate(async () => {
    await fetch('/api/health');
    await fetch('/api/node');
    await fetch('/api/jobs', { method: 'POST', body: '{}' });
    await fetch('/manifest.webmanifest');
    const stream = new EventSource('/api/events');
    await new Promise((resolve) => {
      stream.onopen = stream.onerror = resolve;
    });
    stream.close();
  });
  expect(seen.map((r) => r.url)).toEqual(expect.arrayContaining(['/api/health', '/api/node', '/api/jobs', '/api/events']));
  expect(seen.filter((r) => r.fromWorker)).toEqual([]);

  // A navigation to an /api address, which is also how a download starts, goes straight to the node.
  for (const address of ['/api/health', '/api']) {
    const response = (await page.goto(address))!;
    expect(response.fromServiceWorker(), address).toBe(false);
  }

  await app.open();
  expect(await app.stored()).toEqual({ caches: [], databases: [] });
});

for (const theme of ['dark', 'light'] as const) {
  test(`an unreachable node gives the offline page, ${theme}, and Try again brings the app back`, async ({ page, node }) => {
    const app = new AppShellPage(page);
    const offline = new OfflinePage(page);
    await page.emulateMedia({ colorScheme: theme === 'dark' ? 'light' : 'dark' });
    await app.open();
    await app.controllingWorker();
    await page.evaluate((chosen) => localStorage.setItem('tutti-theme', chosen), theme);

    await node.stop();
    try {
      const response = (await page.reload())!;
      expect(response.status()).toBe(503);
      expect(response.headers()['cache-control']).toBe('no-store');
      const csp = response.headers()['content-security-policy'];
      expect(csp).toContain("default-src 'none'");
      expect(csp).toContain("script-src 'nonce-");
      expect(csp).not.toMatch(/unsafe-inline|unsafe-eval/);

      const requests: string[] = [];
      page.on('request', (r) => requests.push(r.url()));
      await expect(offline.heading).toBeVisible();
      await expect(page.locator('html')).toHaveAttribute('data-theme', theme);
      await expect(page.locator('body')).toHaveCSS(
        'background-color',
        theme === 'dark' ? 'rgb(14, 13, 18)' : 'rgb(246, 243, 238)',
      );
      for (const width of [320, 1280]) {
        await page.setViewportSize({ width, height: 720 });
        expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
      }
      const axe = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze();
      expect(axe.violations).toEqual([]);
      await page.keyboard.press('Tab');
      await expect(offline.tryAgain).toBeFocused();
      expect(requests).toEqual([]);
      expect(await app.stored()).toEqual({ caches: [], databases: [] });
    } finally {
      await node.start();
    }

    await offline.tryAgain.click();
    await expect(offline.heading).toHaveCount(0);
    await page.locator('app-root > *').first().waitFor();
  });
}

test('a gateway that answers 502, 503 or 504 also gives the offline page', async ({ page, node }) => {
  const app = new AppShellPage(page);
  const offline = new OfflinePage(page);
  await app.open();
  await app.controllingWorker();

  await node.stop();
  let status = 502;
  const gateway = createServer((_, res) => res.writeHead(status).end('gateway error'));
  try {
    await new Promise<void>((resolve) => gateway.listen(node.port, resolve));
    for (status of [502, 503, 504]) {
      await page.reload();
      await expect(offline.heading, `${status}`).toBeVisible();
    }
    status = 500; // any other answer is the node's own and is shown as it came
    await page.reload();
    await expect(page.locator('body')).toHaveText('gateway error');
  } finally {
    gateway.closeAllConnections();
    await new Promise((resolve) => gateway.close(resolve));
    await node.start();
  }
});

test('a reload after a redeploy runs the new build and the new worker takes over at once', async ({ page, context, node }) => {
  const app = new AppShellPage(page);
  await app.open();
  await app.controllingWorker();
  const other = new AppShellPage(await context.newPage()); // a second open window does not hold the update back
  await other.open();
  await other.controllingWorker();

  const index = path.join(node.webRoot, 'index.html');
  await writeFile(index, (await readFile(index, 'utf8')).replace('<head>', '<head><meta name="build" content="next">'));
  await appendFile(path.join(node.webRoot, 'sw.js'), '\nself.addEventListener("message", (e) => e.source.postMessage("next build"));\n');

  await page.reload();
  await expect(page.locator('meta[name="build"]')).toHaveAttribute('content', 'next');
  await app.updateWorker();
  for (const window of [app, other]) {
    const answer = await window.page.evaluate(
      () =>
        new Promise((resolve) => {
          navigator.serviceWorker.addEventListener('message', (e) => resolve(e.data), { once: true });
          navigator.serviceWorker.startMessages();
          navigator.serviceWorker.controller!.postMessage('which build');
        }),
    );
    expect(answer).toBe('next build');
  }
});
