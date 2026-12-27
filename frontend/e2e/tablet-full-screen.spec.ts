// Traces to: L2-305, L2-302 AC5, L2-303 AC4. Full screen by touch throughout tablet mode.
import { expect, test } from '@playwright/test';
import { TabletPage } from './pages/tablet-page';

test.use({ hasTouch: true, viewport: { width: 1280, height: 800 } });
test.afterEach(() => expect([...TabletPage.refused]).toEqual([]));

// L2-305 AC1, AC2
test('one tap enters full screen, follows the work and leaves with Standard view', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open();
  const button = ui.fullScreen;
  await expect(button).toHaveAttribute('aria-pressed', 'false');
  await expect(button).toHaveAttribute('title', 'Enter full screen');
  await button.tap();
  await expect(button).toHaveAttribute('aria-pressed', 'true');
  expect(await page.evaluate(() => document.fullscreenElement === document.documentElement)).toBe(true);
  await ui.place('New job').tap();
  const prompt = page.getByRole('textbox', { name: 'What should it do?' });
  await prompt.fill('Export invoices');
  await expect(button).toHaveAttribute('title', 'Exit full screen');
  await page.evaluate(() => document.exitFullscreen());
  await expect(button).toHaveAttribute('aria-pressed', 'false');
  await button.press('Enter');
  await expect(button).toHaveAttribute('aria-pressed', 'true');
  await button.press('Space');
  await expect(button).toHaveAttribute('aria-pressed', 'false');
  await expect(button).toBeFocused();
  await expect(prompt).toHaveValue('Export invoices');
  await ui.place('Setup').tap();
  await expect(button).toHaveCount(1);
  await button.tap();
  await expect(button).toHaveAttribute('aria-pressed', 'true');
  await ui.link('Standard view').tap();
  await expect(page).toHaveURL(/\/jobs$/);
  await expect.poll(() => page.evaluate(() => !!document.fullscreenElement)).toBe(false);
  await expect(button).toHaveCount(0);
});

// L2-305 AC1
test('Full screen works while Now is loading and after the request fails', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  let release!: () => void;
  const pending = new Promise<void>((resolve) => { release = resolve; });
  await page.route(/\/api\/workflows(\?|$)/, async (route) => {
    await pending;
    await route.fulfill({ status: 503, json: { title: 'Storage is unavailable' } });
  });
  await ui.open();
  await expect(page.getByRole('status', { name: 'Loading' })).toBeVisible();
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  release();
  await expect(ui.title).toHaveText('Couldn’t load your workflows');
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'false');
});

// L2-305 AC1, AC5
test('Full screen stays in reach when the page and places scroll and the tablet rotates', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await ui.option('Largest').tap();
  await ui.option('Right').tap();
  for (const [width, height] of [[844, 390], [768, 1024], [320, 640]]) {
    await page.setViewportSize({ width, height });
    await ui.place('Setup').scrollIntoViewIfNeeded();
    await page.getByRole('main').evaluate((main) => main.scrollTo(0, main.scrollHeight));
    await expect(ui.fullScreen).toBeInViewport({ ratio: 1 });
    const box = (await ui.fullScreen.boundingBox())!;
    expect(Math.min(box.width, box.height)).toBeGreaterThanOrEqual(width >= 768 ? 64 : 44);
    expect(box.x).toBeGreaterThan(width / 2);
    expect(await ui.sideways()).toBe(false);
    await expect(page.getByRole('navigation', { name: 'Tablet mode' }).getByRole('link')).toHaveCount(5);
  }
});

// L2-305 AC3
test('the dialog keeps its fields and focus while toggling full screen', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/workflows?show=start');
  await ui.button(/Publish a page/).tap();
  const field = ui.dialog.getByRole('textbox', { name: /page/ });
  await field.fill('About us');
  await expect(ui.fullScreen).toHaveCount(1);
  await ui.fullScreen.press('Enter');
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await expect(ui.dialog.getByRole('button', { name: 'Full screen' })).toBeFocused();
  await expect(field).toHaveValue('About us');
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'false');
  await expect(ui.dialog).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(ui.dialog).toHaveCount(0);
  await expect(ui.fullScreen).toBeInViewport();
});

// L2-305 AC3, L2-303 AC4
test('Across the room keeps its own button without a tap opening Now', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await ui.link('Across the room').tap();
  await expect(page).toHaveURL(/\/tablet\/glance$/);
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'false');
  await expect(page).toHaveURL(/\/tablet\/glance$/);
  await page.touchscreen.tap(700, 500);
  await expect(page).toHaveURL(/\/tablet$/);
});

// L2-305 AC3, AC5
test('the largest text leaves Full screen and the dialog actions reachable in short landscape', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await ui.option('Largest').tap();
  await page.setViewportSize({ width: 844, height: 390 });
  await ui.place('Workflows').tap();
  await ui.option('Start').tap();
  await ui.button(/Publish a page/).tap();
  await expect(ui.dialog).toBeVisible();
  const start = ui.dialog.getByRole('button', { name: 'Start run' });
  await start.scrollIntoViewIfNeeded();
  await expect(start).toBeInViewport({ ratio: 1 });
  await expect(ui.fullScreen).toBeInViewport({ ratio: 1 });
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await ui.dialog.getByRole('button', { name: 'Cancel' }).tap();
  await expect(ui.dialog).toHaveCount(0);
});

// L2-305 AC4
test('a refusal warns once and allows another try', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/jobs/j1');
  await page.evaluate(() => {
    document.documentElement.requestFullscreen = async () => {
      delete (document.documentElement as Partial<HTMLElement>).requestFullscreen;
      document.dispatchEvent(new Event('fullscreenerror'));
      throw new TypeError('denied');
    };
  });
  await ui.fullScreen.tap();
  await expect(page.getByText("Couldn't go full screen")).toHaveCount(1);
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'false');
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
});

// L2-305 AC6, L2-306 AC4
for (const [view, path] of [['Now', ''], ['a dialog', '/jobs/j1'], ['Across the room', '/glance']]) {
  test(`stacked warnings leave the screen controls reachable in ${view}`, async ({ page }) => {
    const ui = await new TabletPage(page).setup();
    if (path === '/jobs/j1') {
      ui.jobs[0] = {
        ...ui.jobs[0],
        title: 'Export the last twelve months of invoices and payments for every account in the workspace and publish a summary of the totals',
      };
    }
    await ui.open('/setup');
    await ui.option('Right').tap();
    await ui.option('Largest').tap();
    await page.setViewportSize({ width: 844, height: 390 });
    await ui.open(path);
    if (path === '/jobs/j1') {
      await ui.button('Cancel job').tap();
      await expect(ui.dialog).toBeVisible();
    }

    await page.evaluate(() => {
      document.documentElement.requestFullscreen = async () => { throw new TypeError('denied'); };
    });
    const dismiss = page.getByRole('button', { name: 'Dismiss', exact: true });
    await ui.fullScreen.tap();
    await expect(dismiss).toHaveCount(1);
    // Make two separate attempts on the tablet's fixed clock.
    await page.clock.setFixedTime(new Date(await page.evaluate(() => Date.now() + 1000)));
    await ui.fullScreen.tap();
    await expect(dismiss).toHaveCount(2);
    const stack = page.locator('tutti-toast-region');
    const clearance = async () => {
      const control = (await ui.fullScreen.boundingBox())!;
      return (await stack.boundingBox())!.y - control.y - control.height;
    };
    expect(await clearance()).toBeGreaterThanOrEqual(0);
    await dismiss.last().tap({ trial: true });
    await ui.fullScreen.tap({ trial: true });
    if (path === '/jobs/j1') {
      await page.setViewportSize({ width: 568, height: 320 });
      await ui.fullScreen.tap({ trial: true });
      await expect.poll(clearance, { timeout: 1000 }).toBeGreaterThanOrEqual(0);
    } else {
      await ui.desktop.tap({ trial: true });
    }

    await page.setViewportSize({ width: 320, height: 640 });
    await page.evaluate(() => { delete (document.documentElement as Partial<HTMLElement>).requestFullscreen; });
    await ui.fullScreen.tap();
    await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
    await ui.fullScreen.tap();
    await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'false');
    await dismiss.first().tap();
    await expect(dismiss).toHaveCount(1);
    await dismiss.first().tap();
    await expect(dismiss).toHaveCount(0);
  });
}

// L2-305 AC4
test('a browser without full screen still has all five places and no toggle', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await page.addInitScript(() => Object.defineProperty(document, 'fullscreenEnabled', { value: false }));
  await ui.open();
  await expect(ui.fullScreen).toHaveCount(0);
  await ui.place('Setup').tap();
  await expect(ui.fullScreen).toHaveCount(0);
  await expect(page.getByRole('navigation', { name: 'Tablet mode' }).getByRole('link')).toHaveCount(5);
});
