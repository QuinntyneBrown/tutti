// Traces to L2-322, L2-323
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
    await page.goto(path);
    const refresh = page.getByRole('button', { name: 'Refresh UI' });
    await expect(refresh).toBeInViewport();
    await page.getByRole('button', { name: 'Full screen' }).click();
    await expect(page.getByRole('button', { name: 'Full screen' })).toHaveAttribute('aria-pressed', 'true');
    const url = page.url();
    const documents: string[] = [];
    page.on('request', request => {
      if (request.isNavigationRequest()) documents.push(request.url());
    });
    await Promise.all([page.waitForEvent('load'), refresh.press('Enter')]);
    await expect(refresh).toBeVisible();
    expect(page.url()).toBe(url);
    expect(documents).toEqual([url]);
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
    await Promise.all([page.waitForEvent('load'), refresh.tap()]);
    await expect(refresh).toBeVisible();
    await expect(page).toHaveURL(/\/tablet\/setup$/);
  });
});
