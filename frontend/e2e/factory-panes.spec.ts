// Traces to: L2-268 AC1-AC7. The real app in Chromium, with the node's API stubbed.
import { expect, test, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { stubApi } from './stub-api';

const KEY = 'tutti.factory.panes';
const columns = 'Resize Computers and Jobs';
const rows = 'Resize Jobs and Activity';

async function open(page: Page, width = 1400, height = 900) {
  await page.setViewportSize({ width, height });
  await stubApi(page);
  await page.goto('/jobs');
  await expect(page.locator('.job-list__row').first()).toBeVisible();
}

/** The panel sections: Computers, Jobs, Activity. */
async function boxes(page: Page) {
  // The app renders on the next frame after a key or a pointer move.
  await page.evaluate(() => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(done))));
  const [computers, jobs, activity] = await page.locator('main.factory-layout section.panel').evaluateAll((els) =>
    els.map((el) => {
      const { x, y, width, height, right, bottom } = el.getBoundingClientRect();
      return { x, y, width, height, right, bottom };
    }),
  );
  return { computers, jobs, activity };
}

const divider = (page: Page, name: string) => page.getByRole('separator', { name });

/** Presses on the divider, a few pixels off its 1px line, and moves the pointer by (dx, dy). */
async function drag(page: Page, name: string, dx: number, dy: number) {
  const box = (await divider(page, name).boundingBox())!;
  const x = box.x + (name === columns ? 4 : box.width / 2);
  const y = box.y + (name === columns ? box.height / 2 : 3);
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + dx, y + dy, { steps: 8 });
  await page.mouse.up();
}

const near = (actual: number, expected: number) => expect(Math.abs(actual - expected)).toBeLessThanOrEqual(1.5);

test.describe('Factory page dividers (L2-268)', () => {
  test('with nothing stored the layout is 5:7 with a 14rem Activity row under 1px lines', async ({ page }) => {
    await open(page);
    const b = await boxes(page);
    near(b.computers.width, (1400 - 1) * (5 / 12));
    near(b.activity.height, 224);
    near(b.jobs.x - b.computers.right, 1);
    near(b.activity.y - b.jobs.bottom, 1);
    expect(await page.evaluate((key) => localStorage.getItem(key), KEY)).toBeNull();
  });

  test('dragging the lines resizes the panels, without selecting text', async ({ page }) => {
    await open(page);
    const before = await boxes(page);
    await drag(page, rows, 0, -120);
    let after = await boxes(page);
    near(after.jobs.height, before.jobs.height - 120);
    near(after.activity.height, before.activity.height + 120);
    await drag(page, rows, 0, 60);
    near((await boxes(page)).jobs.height, before.jobs.height - 60);
    await drag(page, columns, 90, 0);
    after = await boxes(page);
    near(after.computers.width, before.computers.width + 90);
    near(after.jobs.width, before.jobs.width - 90);
    await drag(page, columns, -150, 0);
    near((await boxes(page)).computers.width, before.computers.width - 60);
    expect(await page.evaluate(() => window.getSelection()!.toString())).toBe('');
  });

  test('shows a resize cursor and an accent line on hover and during a drag', async ({ page }) => {
    await open(page);
    for (const [name, cursor] of [
      [columns, 'col-resize'],
      [rows, 'row-resize'],
    ]) {
      const line = divider(page, name);
      const colour = () => line.evaluate((el) => getComputedStyle(el, '::after').backgroundColor);
      const resting = await colour();
      expect(await line.evaluate((el) => getComputedStyle(el).cursor)).toBe(cursor);
      await line.hover();
      await expect.poll(colour).not.toBe(resting);
      await page.mouse.down();
      // Far from the line, the drag still holds.
      await page.mouse.move(5, 5);
      await expect(line).toHaveClass(/splitter--dragging/);
      expect(await colour()).not.toBe(resting);
      await page.mouse.up();
      await expect(line).not.toHaveClass(/splitter--dragging/);
    }
  });

  test('keeps every panel at its minimum size, scrolling its own content, also after the window shrinks', async ({ page }) => {
    await open(page);
    await drag(page, columns, -2000, 0);
    near((await boxes(page)).computers.width, 360);
    await drag(page, columns, 2000, 0);
    near((await boxes(page)).jobs.width, 560);
    await drag(page, rows, 0, -2000);
    near((await boxes(page)).jobs.height, 280);
    await drag(page, rows, 0, 2000);
    near((await boxes(page)).activity.height, 96);

    await page.setViewportSize({ width: 1000, height: 600 });
    await expect.poll(async () => Math.round((await boxes(page)).jobs.width)).toBe(560);
    const b = await boxes(page);
    expect(b.computers.width).toBeGreaterThanOrEqual(359);
    expect(b.activity.bottom).toBeLessThanOrEqual(600.5);
    const overflow = await page.evaluate(() => ({
      x: document.documentElement.scrollWidth - document.documentElement.clientWidth,
      y: document.documentElement.scrollHeight - document.documentElement.clientHeight,
      panels: [...document.querySelectorAll('main.factory-layout section.panel')].map((p) => p.scrollWidth - p.clientWidth),
    }));
    expect(overflow).toEqual({ x: 0, y: 0, panels: [0, 0, 0] });
  });

  test('the keyboard moves the dividers, and a reload keeps the sizes', async ({ page }) => {
    await open(page);
    const before = await boxes(page);
    const vertical = divider(page, columns);
    await vertical.focus();
    await expect(vertical).toHaveAttribute('aria-orientation', 'vertical');
    await page.keyboard.press('ArrowRight');
    await page.keyboard.press('ArrowRight');
    near((await boxes(page)).computers.width, before.computers.width + 16);
    await page.keyboard.press('Home');
    await expect(vertical).toHaveAttribute('aria-valuenow', '360');
    await page.keyboard.press('End');
    await expect(vertical).toHaveAttribute('aria-valuenow', (await vertical.getAttribute('aria-valuemax'))!);
    await page.keyboard.press('ArrowLeft');

    const horizontal = divider(page, rows);
    await horizontal.focus();
    await expect(horizontal).toHaveAttribute('aria-orientation', 'horizontal');
    await page.keyboard.press('Home');
    await expect(horizontal).toHaveAttribute('aria-valuenow', '280');
    await page.keyboard.press('End');
    await expect(horizontal).toHaveAttribute('aria-valuenow', (await horizontal.getAttribute('aria-valuemax'))!);
    await page.keyboard.press('ArrowUp');
    await page.keyboard.press('ArrowUp');

    const chosen = await boxes(page);
    near(chosen.activity.height, 96 + 16);
    await page.reload();
    await expect(page.locator('.job-list__row').first()).toBeVisible();
    await expect.poll(async () => Math.round((await boxes(page)).activity.height)).toBe(Math.round(chosen.activity.height));
    near((await boxes(page)).computers.width, chosen.computers.width);

    await divider(page, columns).dblclick({ position: { x: 0.5, y: 100 } });
    await divider(page, rows).dblclick({ position: { x: 100, y: 0.5 } });
    near((await boxes(page)).computers.width, before.computers.width);
    near((await boxes(page)).activity.height, 224);
    expect(await page.evaluate((key) => localStorage.getItem(key), KEY)).toBeNull();
  });

  test('an unreadable stored value gives the default layout', async ({ page }) => {
    await page.addInitScript((key) => localStorage.setItem(key, '{oops'), KEY);
    await open(page);
    near((await boxes(page)).activity.height, 224);
  });

  test('at phone width the panels stack without dividers, whatever was stored', async ({ page }) => {
    await page.addInitScript((key) => localStorage.setItem(key, '{"primaryWidth":600,"bottomHeight":400}'), KEY);
    await open(page, 375, 800);
    await expect(page.getByRole('separator')).toHaveCount(0);
    const b = await boxes(page);
    near(b.computers.width, 375);
    near(b.jobs.width, 375);
    expect(b.jobs.y).toBeGreaterThanOrEqual(b.computers.bottom - 1);
    expect(b.activity.y).toBeGreaterThanOrEqual(b.jobs.bottom - 1);
  });

  for (const scheme of ['light', 'dark'] as const)
    test(`has no serious accessibility violations with a focused divider in the ${scheme} theme`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await open(page);
      await divider(page, rows).focus();
      const results = await new AxeBuilder({ page }).analyze();
      expect(results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical')).toEqual([]);
    });
});
