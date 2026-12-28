// Traces to: L2-307, L2-303 AC4, L2-305 AC5–6. Opening a terminal on the host.
import { expect, test } from '@playwright/test';
import { TabletPage } from './pages/tablet-page';

test.use({ hasTouch: true, viewport: { width: 1280, height: 800 } });
test.afterEach(() => expect([...TabletPage.refused]).toEqual([]));

const OPEN = 'POST /node/terminal';

// AC1, AC2
test('one tap opens one terminal and keeps an unsent job', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  let opened = () => {};
  ui.opening = new Promise((resolve) => (opened = resolve));
  await ui.open('/new');
  const prompt = page.getByRole('textbox', { name: 'What should it do?' });
  await prompt.fill('Add release notes');
  await expect(ui.terminal).toHaveText('Terminal');
  await ui.terminal.tap();
  await expect(ui.terminal).toHaveAttribute('aria-disabled', 'true');
  await ui.terminal.tap({ force: true });
  await ui.terminal.press('Enter');
  opened();
  await expect(ui.terminal).not.toHaveAttribute('aria-disabled');
  await expect(ui.terminal).toBeFocused();
  expect(ui.sent(OPEN)).toEqual([{}]);
  await expect(prompt).toHaveValue('Add release notes');
  await expect(page).toHaveURL(/\/tablet\/new$/);
  await ui.terminal.press('Space');
  await expect.poll(() => ui.sent(OPEN).length).toBe(2);
});

// AC1
test('Terminal is on every page and stays there while the page scrolls', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  for (const path of ['', '/jobs', '/jobs/j1', '/new', '/workflows', '/workflows/r2', '/setup', '/glance']) {
    await ui.open(path);
    await page.getByRole('main').evaluate((el) => el.scrollTo(0, el.scrollHeight));
    await expect(ui.terminal, path).toBeInViewport({ ratio: 1 });
  }
  await ui.terminal.tap();
  await expect.poll(() => ui.sent(OPEN).length).toBe(1);
  await expect(page).toHaveURL(/\/tablet\/glance$/);
  await ui.open('/jobs/j1');
  await ui.button('Cancel job').tap();
  await expect(ui.dialog).toBeVisible();
  await expect(ui.terminal).toHaveCount(0);
});

// AC4
test('a terminal that cannot open gives one warning and can be tried again', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  ui.broken.add('/node/terminal');
  await ui.open();
  await ui.terminal.tap();
  const toast = page.locator('tutti-toast').filter({ hasText: "Couldn't open a terminal" });
  await expect(toast).toHaveCount(1);
  await expect(ui.terminal).not.toHaveAttribute('aria-disabled');
  await ui.terminal.tap();
  await expect(toast).toHaveCount(1);
  ui.broken.clear();
  await ui.terminal.tap();
  await expect.poll(() => ui.sent(OPEN).length).toBe(1);
  await expect(toast).toHaveCount(0);
});

// AC6
for (const size of ['Large', 'Largest'])
  for (const side of ['Left', 'Right'])
    test(`three separate targets fit every screen, ${size} on the ${side}`, async ({ page }) => {
      const ui = await new TabletPage(page).setup();
      await ui.open('/setup');
      await ui.option(size).first().tap();
      await ui.option(side).tap();
      for (const path of ['', '/glance']) {
        await ui.open(path);
        for (const [width, height] of [[320, 640], [360, 740], [568, 320], [600, 960], [768, 1024], [844, 390], [1024, 768], [1280, 800]]) {
          await ui.resize(width, height);
          const at = `${path} ${width}×${height}`;
          const boxes = [];
          for (const control of [ui.fullScreen, ui.desktop, ui.terminal]) {
            await expect(control, at).toBeInViewport({ ratio: 1 });
            const box = (await control.boundingBox())!;
            expect(Math.min(box.width, box.height), at).toBeGreaterThanOrEqual(width >= 768 ? 63.5 : 44);
            for (const other of boxes)
              expect(
                box.x >= other.x + other.width || other.x >= box.x + box.width || box.y >= other.y + other.height || other.y >= box.y + box.height, at,
              ).toBe(true);
            boxes.push(box);
          }
          expect(await ui.sideways(), at).toBe(false);
          if (path) continue;
          for (const name of ['Now', 'Jobs', 'New job', 'Workflows', 'Setup']) {
            await ui.place(name).scrollIntoViewIfNeeded();
            const box = (await ui.place(name).boundingBox())!;
            expect(box.x, `${name} ${at}`).toBeGreaterThanOrEqual(0);
            expect(box.x + box.width, `${name} ${at}`).toBeLessThanOrEqual(width);
            const spills = await ui.place(name).evaluate((el) => el.scrollWidth > el.clientWidth + 1);
            expect(spills, `${name} ${at}`).toBe(false);
          }
        }
      }
    });

// AC6, L2-305 AC6
test('notifications leave Terminal in reach on short screens', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/setup');
  await ui.option('Largest').tap();
  await ui.option('Right').tap();
  ui.broken.add('/node/terminal');
  await page.evaluate(() => {
    document.documentElement.requestFullscreen = async () => { throw new TypeError('denied'); };
  });
  await ui.resize(844, 390);
  await ui.fullScreen.tap();
  await ui.terminal.tap();
  await expect(page.locator('tutti-toast')).toHaveCount(2);
  for (const [width, height] of [[844, 390], [568, 320], [320, 640], [768, 1024]]) {
    await ui.resize(width, height);
    for (const control of [ui.fullScreen, ui.desktop, ui.terminal]) await control.tap({ trial: true });
    for (const dismiss of await ui.button('Dismiss').all()) {
      await dismiss.scrollIntoViewIfNeeded();
      await dismiss.tap({ trial: true });
    }
  }
});
