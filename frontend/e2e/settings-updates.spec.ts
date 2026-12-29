// Traces to L2-322, L2-323 (381)
import { expect, test } from '@playwright/test';
import { TabletPage } from './pages/tablet-page';
import { stubApi } from './stub-api';

test('About shows independent status and prepares one update even on repeated clicks', async ({ page }) => {
  await stubApi(page);
  await page.route('**/api/node/settings', route => route.fulfill({ json: {
    name: 'Studio', slots: 1, accepting: true, labels: [], agents: [],
  } }));
  await page.route('**/api/node/update/status', route => route.fulfill({ json: {
    watcher: 'Last check failed', updates: 'Update available · 1.4.213',
  } }));
  let launches = 0;
  let release!: () => void;
  const pending = new Promise<void>(resolve => release = resolve);
  await page.route('**/api/node/update/terminal', async route => {
    expect(route.request().method()).toBe('POST');
    launches++;
    await pending;
    await route.fulfill({ status: 409 });
  });
  await page.setViewportSize({ width: 320, height: 720 });
  await page.goto('/settings');
  await expect(page.getByText('Last check failed')).toBeVisible();
  await expect(page.getByText('Update available · 1.4.213')).toBeVisible();
  const button = page.getByRole('button', { name: 'Open update terminal' });
  await button.click();
  await page.getByText('Opening…').dispatchEvent('click');
  release();
  await expect(page.getByText(/Run tutti update-check/)).toBeVisible();
  expect(launches).toBe(1);
  await expect(button).toBeEnabled();
});

for (const path of ['/jobs', '/tablet/jobs', '/tablet/glance']) {
  test('Refresh UI reloads ' + path, async ({ page }) => {
    if (path === '/jobs') await stubApi(page);
    else await new TabletPage(page).setup();
    await page.goto(path + '?view=all#top');
    const refresh = page.getByRole('button', { name: 'Refresh UI' });
    await expect(refresh).toBeInViewport();
    await page.getByRole('button', { name: 'Full screen' }).click();
    await expect(page.getByRole('button', { name: 'Full screen' })).toHaveAttribute('aria-pressed', 'true');
    const url = page.url();
    const documents: string[] = [];
    page.on('request', request => {
      if (request.isNavigationRequest()) documents.push(request.url());
    });
    const original = await page.evaluateHandle(() => {
      const changes: boolean[] = [];
      document.addEventListener('fullscreenchange', () => changes.push(!!document.fullscreenElement));
      return { root: document.documentElement, changes };
    });
    for (let i = 0; i < 2; i++) {
      const oldButton = await refresh.elementHandle();
      const data = page.waitForRequest('**/api/node');
      await refresh.press('Enter');
      await data;
      await expect.poll(() => oldButton!.evaluate(el => el.isConnected)).toBe(false);
      await expect(page.getByRole('button', { name: 'Full screen' })).toHaveAttribute('aria-pressed', 'true');
      expect(await original.evaluate(({ root, changes }) => root === document.fullscreenElement && !changes.length)).toBe(true);
    }
    await expect(refresh).toBeVisible();
    expect(page.url()).toBe(url);
    expect(documents).toEqual([]);
  });
}

test.describe('touch refresh', () => {
  test.use({ hasTouch: true, viewport: { width: 320, height: 640 } });
  test('works without the full screen API on a narrow tablet', async ({ page }) => {
    const ui = await new TabletPage(page).setup();
    await page.addInitScript(() => Object.defineProperty(document, 'fullscreenEnabled', { value: false }));
    await ui.open('/setup');
    const refresh = ui.button('Refresh UI');
    await expect(refresh).toBeInViewport({ ratio: 1 });
    const oldButton = await refresh.elementHandle();
    await refresh.tap();
    await expect.poll(() => oldButton!.evaluate(el => el.isConnected)).toBe(false);
    await expect(refresh).toBeVisible();
    await expect(page).toHaveURL(/\/tablet\/setup$/);
  });
});

test('failed refresh keeps the app and a retry picks up a new entry and styles once', async ({ page }) => {
  await stubApi(page);
  await page.goto('/jobs');
  const button = page.getByRole('button', { name: 'Refresh UI' });
  await expect(button).toBeVisible();
  const main = await page.locator('script[src*="main"]').first().getAttribute('src');
  let checks = 0;
  await page.route('/', async route => {
    if (++checks === 1) return route.fulfill({ status: 503 });
    const response = await route.fetch();
    const body = (await response.text()).replace('src="' + main + '"', 'src="main-NEW.js"')
      .replace(/href="styles[^"]*\.css"/, 'href="styles-NEW.css"');
    await route.fulfill({ response, body });
  });
  await page.route('**/main-NEW.js', route => route.fulfill({
    contentType: 'text/javascript',
    body: `import { mount } from "${new URL(main!, page.url())}";
      export function mountNew() { document.body.dataset.build = "new"; return mount(); }
      export { mountNew as mount };`,
  }));
  await page.route('**/styles-NEW.css', route => route.fulfill({
    contentType: 'text/css', body: 'body { --build: new; }',
  }));
  await button.click();
  await expect(page.getByText("Couldn't refresh Tutti")).toBeVisible();
  await button.evaluate(el => { el.click(); el.click(); });
  await expect(page.locator('body')).toHaveAttribute('data-build', 'new');
  await expect(button).toBeVisible();
  expect(await page.evaluate(() => getComputedStyle(document.body).getPropertyValue('--build').trim())).toBe('new');
  expect(checks).toBe(2);
});

test('a paired tablet stays in full screen and retains only tablet controls', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await page.route(url => ['/', '/tablet/jobs'].includes(url.pathname), async route => {
    const response = await route.fetch();
    await route.fulfill({ response, body: (await response.text()).replace('__TUTTI_DEVICE__', 'paired') });
  });
  await ui.open('/jobs');
  await ui.fullScreen.click();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  const refresh = ui.button('Refresh UI');
  const original = await refresh.elementHandle();
  await refresh.click();
  await expect.poll(() => original!.evaluate(el => el.isConnected)).toBe(false);
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await expect(ui.desktop).toHaveCount(0);
  await expect(ui.terminal).toHaveCount(0);
});
