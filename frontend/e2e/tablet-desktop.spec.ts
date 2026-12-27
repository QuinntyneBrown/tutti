// Traces to: L2-306, L2-297 AC1–2, L2-302 AC5, L2-303 AC4. Returning to the desktop on the host.
import { expect, test, type Page } from '@playwright/test';
import { TabletPage } from './pages/tablet-page';

test.use({ hasTouch: true, viewport: { width: 1280, height: 800 } });
test.afterEach(() => expect([...TabletPage.refused]).toEqual([]));

async function expectDesktop(page: Page) {
  await expect(page).toHaveURL(/\/jobs$/);
  await expect(page.getByRole('link', { name: 'Tablet mode' })).toBeVisible();
  await expect.poll(() => page.evaluate(() => {
    const root = document.documentElement;
    return [document.fullscreenElement === null, root.dataset['density'], root.dataset['textSize'], getComputedStyle(root).fontSize];
  })).toEqual([true, undefined, undefined, '16px']);
}

// AC1, AC2, AC3
test('one tap on Desktop leaves full screen and remembers the desktop at startup', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await ui.option('Largest').tap();
  await ui.option('Right').tap();
  await page.getByRole('switch', { name: 'Keep the screen on' }).tap();
  await ui.place('Now').tap();
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await expect(ui.desktop).toHaveText('Desktop');
  await ui.desktop.tap();
  await expectDesktop(page);
  await page.goto('/');
  await expectDesktop(page);
  await page.getByRole('link', { name: 'Tablet mode' }).tap();
  await ui.place('Setup').tap();
  await expect(ui.option('Largest')).toBeChecked();
  await expect(ui.option('Right')).toBeChecked();
  await expect(page.getByRole('switch', { name: 'Keep the screen on' })).not.toBeChecked();
});

// AC1, AC2, AC4
test('Desktop works from the keyboard without full screen and keeps an unsent job', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await page.addInitScript(() => Object.defineProperty(document, 'fullscreenEnabled', { value: false }));
  await ui.open('/new');
  const prompt = page.getByRole('textbox', { name: 'What should it do?' });
  await prompt.fill('Add release notes');
  await ui.option('ledger-api').tap();
  await expect(ui.fullScreen).toHaveCount(0);
  await expect(ui.desktop).toBeVisible();
  await ui.desktop.press('Enter');
  await expectDesktop(page);
  expect(ui.sent('POST /jobs')).toEqual([]);
  await page.getByRole('link', { name: 'Tablet mode' }).tap();
  await ui.place('New job').tap();
  await expect(prompt).toHaveValue('Add release notes');
  await expect(ui.option('ledger-api')).toBeChecked();
});

// AC1, AC2
test('Desktop on Across the room goes straight to Jobs instead of opening Now', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/glance');
  await ui.fullScreen.tap();
  await expect(ui.fullScreen).toHaveAttribute('aria-pressed', 'true');
  await expect(ui.desktop).toBeInViewport({ ratio: 1 });
  await ui.desktop.tap();
  await expectDesktop(page);
});

// AC1, AC4
test('the two actions stay in reach after scrolling and rotating with the largest text', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await ui.option('Largest').tap();
  await ui.option('Right').tap();
  for (const [width, height] of [[844, 390], [768, 1024], [320, 640]]) {
    await page.setViewportSize({ width, height });
    await ui.place('Setup').scrollIntoViewIfNeeded();
    await page.getByRole('main').evaluate((el) => el.scrollTo(0, el.scrollHeight));
    await expect(ui.desktop).toBeInViewport({ ratio: 1 });
    await expect(ui.fullScreen).toBeInViewport({ ratio: 1 });
    const desktop = (await ui.desktop.boundingBox())!;
    const screen = (await ui.fullScreen.boundingBox())!;
    expect(Math.min(desktop.width, desktop.height)).toBeGreaterThanOrEqual(width >= 768 ? 64 : 44);
    expect(desktop.x + desktop.width).toBeLessThanOrEqual(screen.x);
    expect(await ui.sideways()).toBe(false);
    await expect(page.getByRole('navigation', { name: 'Tablet mode' }).getByRole('link')).toHaveCount(5);
  }
  await ui.desktop.tap();
  await expect(page).toHaveURL(/\/jobs$/);
});

// AC4
test('a full-screen warning leaves both actions reachable on a narrow screen', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await page.setViewportSize({ width: 320, height: 640 });
  await ui.open();
  await page.evaluate(() => {
    document.documentElement.requestFullscreen = async () => { throw new TypeError('denied'); };
  });
  await ui.fullScreen.tap();
  const toast = page.locator('tutti-toast').filter({ hasText: "Couldn't go full screen" });
  await expect(toast).toBeVisible();
  const warning = (await toast.boundingBox())!;
  expect(warning.y + warning.height).toBeLessThanOrEqual((await ui.desktop.boundingBox())!.y);
  await ui.fullScreen.tap({ trial: true });
  await ui.desktop.tap();
  await expect(page).toHaveURL(/\/jobs$/);
});

// AC4
test('the dialog keeps its own Full screen until it closes, then Desktop returns', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/jobs/j1');
  await ui.button('Cancel job').tap();
  await expect(ui.dialog).toBeVisible();
  await expect(ui.desktop).toHaveCount(0);
  await expect(ui.fullScreen).toHaveCount(1);
  await page.keyboard.press('Escape');
  await expect(ui.dialog).toHaveCount(0);
  await expect(ui.desktop).toBeVisible();
  await ui.desktop.press('Space');
  await expectDesktop(page);
  expect(ui.sent('POST /jobs/j1/cancel')).toEqual([]);
});
