// Traces to: L2-297, L2-298, L2-302, L2-303. Tablet mode, what needs the owner now, its setup and the view from across the room.
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { TabletPage } from './pages/tablet-page';

test.use({ timezoneId: 'America/Toronto', locale: 'en-US', viewport: { width: 1280, height: 800 }, hasTouch: true });

// L2-304 AC4: a paired tablet can do all of this.
test.afterEach(() => expect([...TabletPage.refused]).toEqual([]));

const PAGES = ['', '/jobs', '/jobs/j1', '/jobs/j5', '/new', '/workflows', '/workflows?show=start', '/workflows/r2', '/workflows/r4', '/setup'];

// L2-297 AC1, AC2
test('the owner switches to tablet mode, which stays on until they leave it', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await page.goto('/');
  await expect(page).toHaveURL(/\/jobs$/);
  await page.getByRole('link', { name: 'Tablet mode' }).click();
  await expect(ui.title).toHaveText('2 things need you');
  await page.goto('/');
  await expect(page).toHaveURL(/\/tablet$/);
  // A link to another page still opens that page, at its normal size.
  await page.goto('/workflows');
  await expect(page.getByRole('heading', { level: 1, name: 'Workflows' })).toBeVisible();
  expect(await page.evaluate(() => getComputedStyle(document.documentElement).fontSize)).toBe('16px');
  await ui.open('/setup');
  await page.getByRole('link', { name: 'Standard view' }).tap();
  await expect(page).toHaveURL(/\/jobs$/);
  // The router updates the URL before the tablet shell's cleanup effect runs.
  await expect.poll(() => page.evaluate(() => document.documentElement.dataset['density'])).toBeUndefined();
  await page.goto('/');
  await expect(page).toHaveURL(/\/jobs$/);
});

// L2-297 AC3, AC8, L2-305 AC1, L2-306 AC1, AC4
for (const [width, height] of [[1280, 800], [1920, 1080], [768, 1024]]) {
  test(`every target is large and none overlap at ${width} × ${height}`, async ({ page }) => {
    const ui = await new TabletPage(page).setup();
    await page.setViewportSize({ width, height });
    for (const path of PAGES) {
      await ui.open(path);
      await page.waitForLoadState('networkidle');
      await expect(ui.fullScreen, path).toBeInViewport({ ratio: 1 });
      await expect(ui.desktop, path).toBeInViewport({ ratio: 1 });
      expect(await ui.small(), path).toEqual([]);
      expect(await ui.sideways(), path).toBe(false);
    }
    await ui.open('/jobs/j1');
    await ui.button('Cancel job').tap();
    expect(await ui.small(), 'dialog').toEqual([]);
    await ui.open('/workflows?show=start');
    await ui.button(/Publish a page/).tap();
    await expect(ui.dialog).toBeVisible();
    expect(await ui.small(), 'inputs').toEqual([]);
    await page.route('**/api/workflows/r2/pauses/2', (route) => route.fulfill({ json: { status: 'Paused', round: 0, files: [] } }));
    await ui.open('/workflows/r2');
    await ui.button('Decline').tap();
    expect(await ui.small(), 'decline').toEqual([]);
  });
}

// L2-297 AC5, AC8
test('the places are at the side in landscape and at the bottom in portrait', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open();
  const bar = page.getByRole('navigation', { name: 'Tablet mode' });
  await expect(ui.place('Now')).toHaveAttribute('aria-current', 'page');
  await expect(ui.place('Now ?, 2 need you')).toBeVisible();
  expect((await bar.boundingBox())!.height).toBe(800);
  await page.setViewportSize({ width: 800, height: 1280 });
  // The browser lays the page out again a moment after its size changed.
  const edges = () => bar.evaluate((el) => [el.getBoundingClientRect().width, Math.round(el.getBoundingClientRect().bottom)]);
  await expect.poll(edges).toEqual([800, 1280]);
  await ui.place('Jobs').tap();
  await expect(ui.title).toHaveText('Jobs');
  await expect(ui.place('Jobs')).toHaveAttribute('aria-current', 'page');
});

// L2-297 AC8
for (const theme of ['light', 'dark'] as const) {
  test(`tablet pages pass axe from 320 px in the ${theme} theme`, async ({ page }) => {
    test.slow();
    const ui = await new TabletPage(page).setup();
    await page.emulateMedia({ colorScheme: theme });
    for (const width of [320, 1280]) {
      await page.setViewportSize({ width, height: 800 });
      for (const path of [...PAGES, '/glance']) {
        await page.goto('/tablet' + path);
        await page.waitForLoadState('networkidle');
        expect(await ui.sideways(), path + ' at ' + width).toBe(false);
        const { violations } = await new AxeBuilder({ page }).analyze();
        expect(violations.filter((v) => ['serious', 'critical'].includes(v.impact!)).map((v) => v.id + ' ' + v.nodes[0].html), path + ' at ' + width).toEqual([]);
      }
    }
  });
}

// L2-298 AC1, AC3, AC4
test('Now leads to what needs the owner in one tap', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open();
  await expect(ui.link(/^2 ?Running/)).toBeVisible();
  await expect(ui.link(/^2 ?Waiting/)).toBeVisible();
  await expect(ui.link(/^1 ?Failed today/)).toBeVisible();
  await expect(ui.link(/Visual research/)).toContainText('Failed at “Collect references” · Timed out');
  await expect(ui.link(/Implement CSV invoice export/)).toContainText('Ada\'s MacBook Pro · 12:00');
  await ui.link(/Staging release/).tap();
  await expect(page).toHaveURL(/\/tablet\/workflows\/r2$/);
  await ui.place('Now').tap();
  await ui.link(/Failed today/).tap();
  await expect(page).toHaveURL(/\/tablet\/jobs\?show=failed$/);
});

// L2-298 AC2, AC5
test('Now says when nothing needs the owner and what could not be read', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  ui.runs = [];
  await ui.open();
  await expect(ui.title).toHaveText('Nothing needs you');
  ui.broken.add('/workflows');
  await page.reload();
  await expect(ui.title).toHaveText('Couldn’t load your workflows');
  await expect(ui.fullScreen).toBeInViewport({ ratio: 1 });
  await expect(ui.link(/Implement CSV/)).toBeVisible();
  ui.broken.clear();
  await ui.button('Try again').tap();
  await expect(ui.title).toHaveText('Nothing needs you');
  ui.broken.add('/jobs?active');
  await page.reload();
  await expect(ui.title).toHaveText('Couldn’t load your jobs');
});

// L2-297 AC7
test('a computer in no factory is welcomed first', async ({ page }) => {
  await new TabletPage(page).setup();
  await page.route('**/api/factory', (route) => route.fulfill({ status: 404, json: { status: 404, title: 'Not in a factory' } }));
  await page.goto('/tablet');
  await expect(page).toHaveURL(/\/welcome$/);
});

// L2-302 AC1, AC5
test('text size and side apply at once and are kept', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  const root = () => page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).fontSize));
  const large = await root();
  await ui.option('Largest').tap();
  expect(await root()).toBeGreaterThan(large);
  expect(await ui.sideways()).toBe(false);
  expect(await ui.small()).toEqual([]);
  await ui.option('Right').tap();
  await page.reload();
  await expect(ui.option('Largest')).toBeChecked();
  await expect(page.getByText('Keep the screen on')).toBeVisible();
  const bar = page.getByRole('navigation', { name: 'Tablet mode' });
  await expect.poll(() => bar.evaluate((el) => Math.round(el.getBoundingClientRect().right))).toBe(1280);
  await ui.option('Dark').tap();
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
});

// L2-302 AC2, L2-306 AC2
test('the screen stays on only in tablet mode, until the owner turns it off', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await page.addInitScript(() => {
    const held = { count: 0 };
    Object.assign(window, { held });
    Object.defineProperty(navigator, 'wakeLock', {
      value: {
        request: async () => {
          held.count++;
          return { release: async () => void held.count--, addEventListener: () => undefined, released: false };
        },
      },
    });
  });
  const held = () => page.evaluate(() => (window as unknown as { held: { count: number } }).held.count);
  await ui.open('/setup');
  await expect.poll(held).toBe(1);
  await page.getByRole('switch', { name: 'Keep the screen on' }).tap();
  await expect.poll(held).toBe(0);
  await page.getByRole('switch', { name: 'Keep the screen on' }).tap();
  await expect.poll(held).toBe(1);
  await page.getByRole('link', { name: 'Standard view' }).tap();
  await expect.poll(held).toBe(0);
  await page.getByRole('link', { name: 'Tablet mode' }).tap();
  await expect.poll(held).toBe(1);
  await ui.desktop.tap();
  await expect.poll(held).toBe(0);
});

// L2-302 AC3, AC4
test('this computer is paused at once and accepts jobs only after consent', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await expect(page.getByRole('main')).toContainText('Running · 1 of 2 jobs');
  await expect(page.getByRole('main')).toContainText('Kofi\'s ThinkPad');
  ui.broken.add('/node/settings');
  await ui.button('Pause this computer').tap();
  await expect(page.getByRole('alert')).toContainText('Couldn’t pause');
  await expect(ui.button('Pause this computer')).toBeVisible();
  ui.broken.clear();
  await ui.button('Pause this computer').tap();
  await ui.button('Take jobs again').tap();
  await expect(ui.dialog).toContainText('run jobs on this computer?');
  expect(ui.sent('PUT /node/settings')).toEqual([{ accepting: false }]);
  await ui.dialog.getByRole('button', { name: /accept jobs/ }).tap();
  await expect(ui.button('Pause this computer')).toBeVisible();
});

// L2-303
test('the numbers can be read from across the room', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await ui.link('Across the room').tap();
  await expect(page).toHaveURL(/\/tablet\/glance$/);
  const numbers = page.getByRole('definition');
  await expect(numbers).toHaveText(['2', '2', '1']);
  expect(await numbers.first().evaluate((el) => parseFloat(getComputedStyle(el).fontSize) * 0.72)).toBeGreaterThan(120);
  await expect(page.getByRole('main')).toContainText('9:30');
  await expect(page.getByRole('main')).toContainText('Staging release needs you');
  ui.runs = [];
  await expect(page.getByRole('main')).toContainText('Implement CSV invoice export endpoint', { timeout: 10_000 });
  ui.broken.add('/workflows');
  await expect(page.getByRole('main')).toContainText('Can’t reach Tutti on this computer', { timeout: 10_000 });
  await expect(numbers).toHaveText(['–', '–', '–']);
  await page.touchscreen.tap(700, 500);
  await expect(page).toHaveURL(/\/tablet$/);
});
