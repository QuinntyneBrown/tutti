// Traces to: L2-292 (AC1-AC6): the workflow graph fills the screen and returns to its place.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

const definition = {
  title: 'Invoice export',
  cards: [
    { id: 1, title: 'Export invoices', prompt: 'Build it', kind: 'implement', after: [], x: 56, y: 160 },
    { id: 2, title: 'Test the download', prompt: 'Test it', kind: 'test', after: [1], x: 1600, y: 1500 },
  ],
};

async function open(page: Page, url = '/workflows/r1') {
  await stubApi(page);
  const state = { second: 'Blocked', down: false };
  await page.route('**/api/workflows**', (route) => {
    const path = new URL(route.request().url()).pathname;
    if (/\/(artifacts|notices)$/.test(path) || /\/workflows(\/(templates|loops))?$/.test(path))
      return route.fulfill({ json: [] });
    if (state.down) return route.fulfill({ status: 503, json: {} });
    return route.fulfill({
      json: {
        id: 'r1',
        definition,
        createdAt: new Date().toISOString(),
        status: 'Running',
        hasPendingWork: true,
        jobs: [
          { cardId: 1, jobId: 'a1', status: 'Running' },
          { cardId: 2, jobId: 'a2', status: state.second },
        ],
      },
    });
  });
  await page.goto(url);
  await expect(maximize(page)).toBeVisible();
  return state;
}

const maximize = (page: Page) => page.getByRole('button', { name: 'Maximize workflow' });
const graph = (page: Page) => page.locator('[aria-label="Workflow graph"]');
const card = (page: Page, id: number) => page.locator(`[data-card="${id}"] .workflow-card__face`);
const add = (page: Page, what: string) => page.getByRole('button', { name: `Add ${what}`, exact: true });
const fullScreen = (page: Page) => page.evaluate(() => !!document.fullscreenElement);

async function expectCovering(page: Page) {
  await expect
    .poll(async () => {
      const box = await graph(page).boundingBox();
      const size = await page.evaluate(() => [innerWidth, innerHeight]);
      return box && [box.x, box.y, box.width - size[0], box.height - size[1]].map(Math.round);
    })
    .toEqual([0, 0, 0, 0]);
}

test('a run’s graph covers the screen by keyboard and returns to its place', async ({ page }) => {
  await open(page);
  const button = maximize(page);
  await expect(button).toHaveAttribute('aria-pressed', 'false');
  await expect(button).toHaveAttribute('title', 'Maximize workflow');
  await card(page, 1).click();
  await button.focus();
  await page.evaluate(() => scrollTo(0, 60));
  const scroll = await page.evaluate(() => scrollY);
  const before = await graph(page).boundingBox();

  await page.keyboard.press('Enter');
  await expect(button).toHaveAttribute('aria-pressed', 'true');
  await expect(button).toHaveAttribute('title', 'Restore workflow');
  await expect(button).toBeFocused();
  await expect.poll(() => fullScreen(page)).toBe(true);
  await expectCovering(page);
  const canvas = await page.locator('app-workflow-canvas').boundingBox();
  const height = await page.evaluate(() => innerHeight);
  expect(canvas!.height).toBeGreaterThan(height * 0.8);
  await expect(page.getByRole('dialog', { name: 'Workflow graph' })).toBeVisible();

  await page.keyboard.press('Space');
  await expect(button).toHaveAttribute('aria-pressed', 'false');
  await expect(button).toBeFocused();
  await expect.poll(() => fullScreen(page)).toBe(false);
  await expect(card(page, 1)).toHaveAttribute('aria-pressed', 'true');
  await expect.poll(() => page.evaluate(() => scrollY)).toBe(scroll);
  expect(await graph(page).boundingBox()).toEqual(before);
});

test('returns when the browser leaves full screen, as Escape does', async ({ page }) => {
  await open(page);
  await maximize(page).click();
  await expect.poll(() => fullScreen(page)).toBe(true);
  await page.evaluate(() => document.exitFullscreen());
  await expect(maximize(page)).toHaveAttribute('aria-pressed', 'false');
});

test('keeps full screen that was already on, and ends its own when the page is left', async ({ page }) => {
  await open(page);
  await page.getByRole('button', { name: 'Full screen' }).click();
  await expect.poll(() => fullScreen(page)).toBe(true);
  await maximize(page).click();
  await expectCovering(page);
  await maximize(page).click();
  await expect(maximize(page)).toHaveAttribute('aria-pressed', 'false');
  expect(await fullScreen(page)).toBe(true);
  await page.getByRole('button', { name: 'Full screen' }).click();
  await expect.poll(() => fullScreen(page)).toBe(false);

  await page.getByRole('link', { name: 'Workflows' }).first().click();
  await page.goBack();
  await maximize(page).click();
  await expect.poll(() => fullScreen(page)).toBe(true);
  await page.goBack();
  await expect(maximize(page)).toHaveCount(0);
  await expect.poll(() => fullScreen(page)).toBe(false);
});

test('covers the window without a warning when the browser refuses, and Escape restores it', async ({ page }) => {
  await open(page);
  await page.evaluate(() => {
    document.documentElement.requestFullscreen = () => {
      setTimeout(() => document.dispatchEvent(new Event('fullscreenerror')), 20);
      return Promise.reject(new TypeError('denied'));
    };
  });
  await maximize(page).click();
  await expectCovering(page);
  await page.waitForTimeout(100);
  await expect(page.getByText("Couldn't go full screen")).toHaveCount(0);
  await page.keyboard.press('Escape');
  await expect(maximize(page)).toHaveAttribute('aria-pressed', 'false');
});

test('a run’s status keeps updating in the maximized graph', async ({ page }) => {
  const state = await open(page);
  await maximize(page).click();
  await expect(card(page, 2)).toContainText('Blocked');
  state.second = 'Running';
  await expect(card(page, 2)).toContainText('Running', { timeout: 15_000 });
  await expect(maximize(page)).toHaveAttribute('aria-pressed', 'true');
  state.down = true;
  await expect(graph(page).getByRole('alert')).toContainText('Couldn’t refresh the run', { timeout: 15_000 });
});

test.describe('without the browser’s full screen', () => {
  test.beforeEach(({ page }) =>
    page.addInitScript(() => Object.defineProperty(Document.prototype, 'fullscreenEnabled', { get: () => false })),
  );

  test('a draft is edited in the maximized graph, with its messages and dialogs', async ({ page }) => {
    await open(page, '/workflows/new');
    await maximize(page).click();
    await expect(page.getByText('Workflow parameters')).toBeHidden();
    await add(page, 'job').click();
    await expect(page.locator('[data-card]')).toHaveCount(2);
    await expect(add(page, 'job')).toBeFocused();

    // The first Escape cancels the connection, not the maximized graph.
    const port = page.getByRole('button', { name: 'Connect from job 1' });
    await port.click();
    await expect(page.getByText('Connect job 1 to another step')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.getByText('Connect job 1 to another step')).toHaveCount(0);
    await expect(maximize(page)).toHaveAttribute('aria-pressed', 'true');

    await port.click();
    await card(page, 2).click();
    await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
    await page.getByRole('button', { name: 'Connect from job 2' }).click();
    await card(page, 1).click();
    await expect(graph(page).getByRole('alert')).toContainText(/cycle/i);
    await expect(page.getByRole('alert')).toHaveCount(1);

    // A dialog opens on top, and Escape closes only the dialog.
    await add(page, 'workflow').click();
    const picker = page.getByRole('dialog').filter({ hasNot: page.locator('app-workflow-canvas') });
    await expect(picker).toBeVisible();
    const close = picker.getByRole('button', { name: 'Close' });
    await close.click({ trial: true });
    await page.keyboard.press('Escape');
    await expect(picker).toHaveCount(0);
    await expect(maximize(page)).toHaveAttribute('aria-pressed', 'true');

    await page.keyboard.press('Escape');
    await expect(maximize(page)).toHaveAttribute('aria-pressed', 'false');
    await expect(page.locator('[data-card]')).toHaveCount(2);
    await expect(page.getByText('Workflow parameters')).toBeVisible();
  });

  test('Tab stays inside the maximized graph', async ({ page }) => {
    await open(page);
    await maximize(page).click();
    for (const key of ['Tab', 'Tab', 'Tab', 'Tab', 'Shift+Tab', 'Shift+Tab', 'Shift+Tab', 'Shift+Tab', 'Shift+Tab']) {
      await page.keyboard.press(key);
      expect(await graph(page).evaluate((el) => el.contains(document.activeElement))).toBe(true);
    }
  });

  for (const theme of ['dark', 'light'] as const)
    for (const width of [320, 1280])
      test(`fits and passes axe at ${width}px, ${theme}`, async ({ page }) => {
        await page.setViewportSize({ width, height: 700 });
        await page.addInitScript((t) => localStorage.setItem('tutti-theme', t), theme);
        await open(page);
        await maximize(page).click();
        await expectCovering(page);
        const canvas = page.locator('app-workflow-canvas');
        const sizes = await canvas.evaluate((el) => ({
          page: document.documentElement.scrollWidth - document.documentElement.clientWidth,
          inner: el.scrollWidth - el.clientWidth,
          graph: el.parentElement!.scrollWidth - el.parentElement!.clientWidth,
        }));
        expect(sizes.page).toBeLessThanOrEqual(0);
        expect(sizes.graph).toBeLessThanOrEqual(0);
        expect(sizes.inner).toBeGreaterThan(0);
        const results = await new AxeBuilder({ page }).include('[aria-label="Workflow graph"]').analyze();
        expect(results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical')).toEqual([]);
      });
});

test.describe('on a phone', () => {
  test.use({ hasTouch: true, isMobile: true, viewport: { width: 390, height: 800 } });

  test('the graph covers the window', async ({ page }) => {
    await open(page);
    await maximize(page).tap();
    await expectCovering(page);
    expect(await fullScreen(page)).toBe(false);
    await maximize(page).tap();
    await expect(maximize(page)).toHaveAttribute('aria-pressed', 'false');
  });
});
