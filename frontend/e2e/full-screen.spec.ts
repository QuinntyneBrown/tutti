// Traces to: L2-267 (AC1-AC7): the header's Full screen button in the real app.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

const PAGES = ['/jobs', '/settings'];

async function open(page: Page, url = '/jobs') {
  await stubApi(page);
  await page.goto(url);
}

const toggle = (page: Page) => page.getByRole('button', { name: 'Full screen' });
const fullScreenElement = (page: Page) => page.evaluate(() => document.fullscreenElement?.tagName ?? null);

test.describe('on a desktop', () => {
  test.beforeEach(async ({ page }) => {
    await open(page);
  });

  test('is unpressed beside the theme toggle and enters full screen from the keyboard', async ({ page }) => {
    const button = toggle(page);
    await expect(button).toHaveAttribute('aria-pressed', 'false');
    await expect(button).toHaveAttribute('title', 'Enter full screen');
    const order = await page.evaluate(() => {
      const b = document.querySelector('tutti-full-screen-toggle button')!;
      return b.closest('tutti-full-screen-toggle')!.nextElementSibling?.tagName.toLowerCase();
    });
    expect(order).toBe('tutti-theme-toggle');

    await button.focus();
    await page.keyboard.press('Enter');
    await expect(button).toHaveAttribute('aria-pressed', 'true');
    await expect(button).toHaveAttribute('title', 'Exit full screen');
    await expect(button).toBeFocused();
    expect(await fullScreenElement(page)).toBe('HTML');

    await page.keyboard.press('Space');
    await expect(button).toHaveAttribute('aria-pressed', 'false');
    await expect(button).toHaveAttribute('title', 'Enter full screen');
    await expect(button).toBeFocused();
    expect(await fullScreenElement(page)).toBeNull();
  });

  test('leaves with the button on a click', async ({ page }) => {
    const button = toggle(page);
    await button.click();
    await expect(button).toHaveAttribute('aria-pressed', 'true');
    await button.click();
    await expect(button).toHaveAttribute('aria-pressed', 'false');
  });

  test('shows the real state when full screen ends another way, as Escape does', async ({ page }) => {
    const button = toggle(page);
    await button.click();
    await expect(button).toHaveAttribute('aria-pressed', 'true');
    await page.evaluate(() => document.exitFullscreen());
    await expect(button).toHaveAttribute('aria-pressed', 'false');
    await expect(button).toHaveAttribute('title', 'Enter full screen');
  });

  test('stays pressed on the next page, in its header too', async ({ page }) => {
    await toggle(page).click();
    await expect(toggle(page)).toHaveAttribute('aria-pressed', 'true');
    await page.getByRole('button', { name: 'Settings for this computer' }).click();
    await expect(page.getByRole('dialog', { name: 'This computer' })).toBeVisible();
    await expect(toggle(page)).toHaveAttribute('aria-pressed', 'true');
    expect(await fullScreenElement(page)).toBe('HTML');
  });

  test('keeps working when the browser refuses', async ({ page }) => {
    await page.evaluate(() => {
      document.documentElement.requestFullscreen = () => Promise.reject(new TypeError('denied'));
    });
    const button = toggle(page);
    await button.click();
    await expect(button).toHaveAttribute('aria-pressed', 'false');
    const toast = page.getByText("Couldn't go full screen");
    await expect(toast).toBeVisible();
    await expect(page.getByText("Your browser didn't allow it. You can keep working as before.")).toBeVisible();
    await expect(page.getByText("Couldn't go full screen")).toHaveCount(1);
    await expect(page.getByRole('button', { name: /Switch to (light|dark) theme/ })).toBeEnabled();
    await page.getByRole('button', { name: /Switch to (light|dark) theme/ }).click();
    await expect(page.locator('html')).toHaveAttribute('data-theme', /light|dark/);
  });

  test('says so once when fullscreenerror fires', async ({ page }) => {
    await page.evaluate(() => {
      document.documentElement.requestFullscreen = async () => void document.dispatchEvent(new Event('fullscreenerror'));
    });
    await toggle(page).click();
    await expect(page.getByText("Couldn't go full screen")).toHaveCount(1);
    await expect(toggle(page)).toHaveAttribute('aria-pressed', 'false');
  });
});

test('shows no button, and no space for it, where the browser has no full screen', async ({ page }) => {
  await page.addInitScript(() => Object.defineProperty(Document.prototype, 'fullscreenEnabled', { get: () => false }));
  await open(page);
  await expect(toggle(page)).toHaveCount(0);
  const width = await page.locator('tutti-full-screen-toggle').first().evaluate((el) => el.getBoundingClientRect().width);
  expect(width).toBe(0);
});

test.describe('on a phone', () => {
  test.use({ hasTouch: true, isMobile: true, viewport: { width: 390, height: 800 } });

  for (const url of PAGES) {
    test(`${url} has no button and no sideways scroll`, async ({ page }) => {
      await open(page, url);
      await expect(page.locator('header').first()).toBeVisible();
      await expect(toggle(page)).toHaveCount(0);
      const { scroll, width } = await page.evaluate(() => ({
        scroll: document.documentElement.scrollWidth,
        width: document.documentElement.clientWidth,
      }));
      expect(scroll).toBeLessThanOrEqual(width);
    });
  }
});

for (const theme of ['dark', 'light'] as const) {
  for (const width of [320, 1280]) {
    test(`the header passes axe, fits and has a big enough target at ${width}px, ${theme}`, async ({ page }) => {
      await page.setViewportSize({ width, height: 800 });
      await page.addInitScript((t) => localStorage.setItem('tutti-theme', t), theme);
      await open(page);
      const button = toggle(page);
      await expect(button).toBeVisible();
      // Check contrast after the saved theme and the Jobs content have both rendered.
      await expect(page.locator('html')).toHaveAttribute('data-theme', theme);
      await page.waitForLoadState('networkidle');
      const box = (await button.boundingBox())!;
      expect(box.width).toBeGreaterThanOrEqual(24);
      expect(box.height).toBeGreaterThanOrEqual(24);
      const { scroll, client } = await page.evaluate(() => ({
        scroll: document.documentElement.scrollWidth,
        client: document.documentElement.clientWidth,
      }));
      expect(scroll).toBeLessThanOrEqual(client);
      await button.focus();
      const results = await new AxeBuilder({ page }).analyze();
      expect(results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical')).toEqual([]);
    });
  }
}
