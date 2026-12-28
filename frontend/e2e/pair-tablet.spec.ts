// Traces to: L2-304, L2-297 AC7, L2-302 AC5. Pairing a tablet: the page for the code, Settings, and tablet mode on a paired tablet.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { TabletPage } from './pages/tablet-page';
import { TABLET, stubApi, type Tablets } from './stub-api';

test.use({ timezoneId: 'America/Toronto', locale: 'en-US', viewport: { width: 1280, height: 800 }, hasTouch: true });

// L2-304 AC4: a paired tablet can do all of this.
test.afterEach(() => expect([...TabletPage.refused]).toEqual([]));

/** Serves the page the way the node does for a device on the home network. */
async function servedAs(page: Page, device: () => 'new' | 'paired') {
  await page.route(
    (url) => !url.pathname.startsWith('/api/') && !/\.\w+$|^\/@/.test(url.pathname),
    async (route) => {
      if (route.request().resourceType() !== 'document') return route.fallback();
      const response = await route.fetch();
      await route.fulfill({ response, body: (await response.text()).replace('__TUTTI_DEVICE__', device()) });
    },
  );
}

// AC1, AC2, AC6
test('a tablet that isn’t paired asks for the code, and opens tablet mode with it', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  let device: 'new' | 'paired' = 'new';
  await servedAs(page, () => device);
  const calls: string[] = [];
  page.on('request', (request) => request.url().includes('/api/') && calls.push(new URL(request.url()).pathname));
  let answer = 0;
  await page.route('**/api/pairing', (route) => (answer ? route.fulfill({ status: answer }) : route.abort()));

  await page.goto('/');
  await expect(ui.title).toHaveText('Pair this tablet');
  await expect(page).toHaveTitle('Pair this tablet · Tutti');
  await expect.poll(() => ui.small()).toEqual([]);
  expect((await new AxeBuilder({ page }).analyze()).violations.map((v) => v.id)).toEqual([]);

  await page.getByLabel('Code').fill('482 913');
  await ui.button('Pair').tap();
  await expect(page.getByRole('alert')).toContainText('Can’t reach Tutti.');
  answer = 403;
  await ui.button('Pair').tap();
  await expect(page.getByLabel('Code')).toHaveAccessibleDescription(/That code doesn’t work/);
  expect((await new AxeBuilder({ page }).analyze()).violations.map((v) => v.id)).toEqual([]);

  expect(new Set(calls)).toEqual(new Set(['/api/pairing']));
  answer = 204;
  device = 'paired';
  await ui.button('Pair').tap();
  await expect(page).toHaveURL(/\/tablet$/);
  await expect(ui.title).toHaveText('2 things need you');
});

// AC3, L2-305 AC1, L2-306 AC5
test('a paired tablet has tablet mode and nothing else', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await servedAs(page, () => 'paired');
  for (const path of ['/', '/jobs', '/settings/network', '/workflows/new/x']) {
    await page.goto(path);
    await expect(page, path).toHaveURL(/\/tablet$/);
  }
  await page.goto('/jobs/j1');
  await expect(page).toHaveURL(/\/tablet\/jobs\/j1$/);
  await expect(ui.fullScreen).toBeVisible();
  await expect(ui.desktop).toHaveCount(0);
  await expect(ui.terminal).toHaveCount(0);
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'false');
  await ui.open('/setup');
  await expect(page.getByRole('main')).toContainText('Paired with Ada\'s MacBook Pro. Remove this tablet there: Settings, Network.');
  await expect(ui.link('Standard view')).toHaveCount(0);
  await expect(ui.desktop).toHaveCount(0);
  await expect(ui.terminal).toHaveCount(0);
  await expect.poll(() => ui.small()).toEqual([]);
  await ui.link('Across the room').tap();
  await expect(page).toHaveURL(/\/tablet\/glance$/);
  await expect(ui.fullScreen).toBeVisible();
  await expect(ui.desktop).toHaveCount(0);
  await expect(ui.terminal).toHaveCount(0);
});

// L2-306 AC5, L2-305 AC4
test('a paired tablet without full screen uses the entire bar for the five places', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await servedAs(page, () => 'paired');
  await page.addInitScript(() => Object.defineProperty(document, 'fullscreenEnabled', { value: false }));
  await page.setViewportSize({ width: 320, height: 640 });
  await ui.open();
  await expect(ui.fullScreen).toHaveCount(0);
  await expect(ui.desktop).toHaveCount(0);
  await expect(ui.terminal).toHaveCount(0);
  const first = (await ui.place('Now').boundingBox())!;
  const last = (await ui.place('Setup').boundingBox())!;
  expect(first.x).toBeLessThan(10);
  expect(last.x + last.width).toBeGreaterThan(310);
  expect(await ui.sideways()).toBe(false);
});

// AC5
test('a tablet that is removed asks for a code again', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  let device: 'new' | 'paired' = 'paired';
  await servedAs(page, () => device);
  await ui.open();
  device = 'new';
  await page.route('**/api/**', (route) => route.fulfill({ status: 401 }));
  await expect(ui.title).toHaveText('Pair this tablet');
});

// L2-297 AC7
test('a paired tablet says when the computer is in no factory', async ({ page }) => {
  const ui = new TabletPage(page);
  await stubApi(page, { factory: null });
  await servedAs(page, () => 'paired');
  await page.goto('/');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Tutti isn’t set up yet');
  await expect.poll(() => ui.small()).toEqual([]);
  expect((await new AxeBuilder({ page }).analyze()).violations.map((v) => v.id)).toEqual([]);
  await stubApi(page);
  await page.getByRole('button', { name: 'Try again' }).tap();
  await expect(page).toHaveURL(/\/tablet$/);
});

// AC1, AC2, AC5
test('the owner makes a code, sees the tablet, and removes it', async ({ page }) => {
  const tablets: Tablets = { tablets: [] };
  await stubApi(page, { network: { homeNetwork: true }, tablets });
  await page.goto('/settings/network');
  const part = page.locator('app-tablets-section');
  await part.getByRole('button', { name: 'Pair a tablet' }).click();
  await expect(part).toContainText('On the tablet, open https://adas-macbook-pro.local:7443 and type this code:');
  await expect(part).toContainText('482 913');
  await expect(part).toContainText(/for another 4:\d\d\./);
  await part.getByRole('button', { name: 'Cancel' }).click();
  await expect(part.getByRole('button', { name: 'Pair a tablet' })).toBeVisible();

  tablets.tablets = [{ ...TABLET }];
  await page.reload();
  await part.getByRole('button', { name: 'Remove Android tablet' }).click();
  const dialog = page.getByRole('dialog', { name: 'Remove “Android tablet”?' });
  await expect(dialog.getByRole('button', { name: 'Keep tablet' })).toBeFocused();
  await dialog.getByRole('button', { name: 'Remove tablet' }).click();
  await expect(part.getByRole('list')).toHaveCount(0);
  await expect(page.getByRole('heading', { level: 1 })).toBeFocused();
});

for (const width of [320, 834])
  test(`pairing fits a screen ${width}px wide`, async ({ page }) => {
    await page.setViewportSize({ width, height: 700 });
    await stubApi(page, { network: { homeNetwork: true }, tablets: { tablets: [{ ...TABLET }], code: { code: '482913', expiresAt: '2099-01-01T00:00:00Z' } } });
    await page.goto('/settings/network');
    await expect(page.getByText('482 913')).toBeVisible();
    const ui = new TabletPage(page);
    expect(await ui.sideways()).toBe(false);
    await servedAs(page, () => 'new');
    await page.goto('/');
    await expect(ui.title).toHaveText('Pair this tablet');
    expect(await ui.sideways()).toBe(false);
  });
