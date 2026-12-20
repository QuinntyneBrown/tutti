// Traces to: L2-055 (AC1-AC6). The real app in Chromium at each breakpoint, with the node's API stubbed.
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

async function open(page: Page, width: number, url = '/jobs', height = 900) {
  await page.setViewportSize({ width, height });
  await stubApi(page);
  await page.goto(url);
  await expect(page.locator('.job-list__row').first()).toBeVisible();
}

/** The box of an element, or of its first child when the element itself has no box (display: contents). */
async function box(page: Page, selector: string) {
  return page.locator(selector).first().evaluate((el) => {
    let target: Element = el;
    let r = target.getBoundingClientRect();
    while (r.width === 0 && r.height === 0 && target.firstElementChild) {
      target = target.firstElementChild;
      r = target.getBoundingClientRect();
    }
    return { x: r.x, y: r.y, width: r.width, height: r.height, bottom: r.bottom, right: r.right };
  });
}

/** The page itself never scrolls sideways (L2-055). */
async function expectNoPageScroll(page: Page) {
  const { scroll, width } = await page.evaluate(() => ({
    scroll: document.documentElement.scrollWidth,
    width: document.documentElement.clientWidth,
  }));
  expect(scroll).toBeLessThanOrEqual(width);
}

test.describe('Responsive layouts (L2-055)', () => {
  for (const width of [320, 375, 576, 768, 992, 1200, 1440, 2560]) {
    test(`/jobs has no page-level horizontal scroll at ${width} px`, async ({ page }) => {
      await open(page, width);
      await expectNoPageScroll(page);
    });
  }

  // AC1
  test('under 576 px the panels stack, rows put the status track on a second line, and New job is an icon button', async ({ page }) => {
    await open(page, 375);
    const computers = await box(page, 'app-computers-panel');
    const jobs = await box(page, 'app-jobs-panel');
    const activity = await box(page, 'app-activity-panel');
    expect(jobs.y).toBeGreaterThanOrEqual(computers.bottom - 1);
    expect(activity.y).toBeGreaterThanOrEqual(jobs.bottom - 1);

    const row = page.locator('.job-list__row').first();
    const title = await row.locator('.job-list__title').boundingBox();
    const track = await row.locator('.job-list__track').boundingBox();
    expect(track!.y).toBeGreaterThan(title!.y + title!.height - 1);
    await expect(row.locator('.job-list__computer')).toBeHidden();

    const tabs = await page.locator('.status-tabs').first().evaluate((el) => ({
      overflow: getComputedStyle(el).overflowX,
      wrap: getComputedStyle(el).flexWrap,
    }));
    expect(tabs).toEqual({ overflow: 'auto', wrap: 'nowrap' });

    const newJob = page.getByRole('button', { name: 'New job' });
    await expect(newJob).toBeVisible();
    expect((await newJob.boundingBox())!.width).toBeLessThanOrEqual(48);
    await expect(page.getByRole('button', { name: 'Settings' })).toBeVisible();
    await expect(page.locator('.topbar__brand')).toBeVisible();
  });

  // AC2
  test('from 576 px rows show every column, and under 768 px the New job dialog fills the screen', async ({ page }) => {
    await open(page, 700);
    const computers = await box(page, 'app-computers-panel');
    const jobs = await box(page, 'app-jobs-panel');
    expect(jobs.y).toBeGreaterThanOrEqual(computers.bottom - 1);
    await expect(page.locator('.job-list__row').first().locator('.job-list__computer')).toBeVisible();

    await page.getByRole('button', { name: 'New job' }).click();
    const dialog = page.getByRole('dialog', { name: 'New job' });
    await expect(dialog).toBeVisible();
    const viewport = await page.evaluate(() => ({ width: document.documentElement.clientWidth, height: window.innerHeight }));
    // Polled: the dialog loads on demand (@defer) and settles a frame or two after it shows.
    await expect.poll(async () => (await dialog.boundingBox())?.width ?? 0).toBeGreaterThanOrEqual(viewport.width - 0.5);
    await expect.poll(async () => (await dialog.boundingBox())?.height ?? 0).toBeGreaterThanOrEqual(viewport.height - 0.5);
  });

  // AC3
  test('from 992 px Computers and Jobs are side by side, 5:7, with Activity under Jobs', async ({ page }) => {
    await open(page, 1200);
    const computers = await box(page, 'app-computers-panel');
    const jobs = await box(page, 'app-jobs-panel');
    const activity = await box(page, 'app-activity-panel');
    expect(Math.abs(jobs.y - computers.y)).toBeLessThanOrEqual(1);
    expect(jobs.x).toBeGreaterThanOrEqual(computers.right - 1);
    expect(computers.width / jobs.width).toBeCloseTo(5 / 7, 1);
    expect(Math.abs(activity.x - jobs.x)).toBeLessThanOrEqual(1);
    expect(activity.y).toBeGreaterThanOrEqual(jobs.bottom - 1);
  });

  // AC4
  for (const [width, side] of [
    [1280, true],
    [1000, false],
  ] as const) {
    test(`at ${width} px the job detail shows details and output ${side ? 'side by side' : 'stacked'}`, async ({ page }) => {
      await open(page, width, '/jobs/b2');
      const facts = await box(page, '.job-detail__facts');
      const output = await box(page, '.job-detail__output');
      if (side) {
        expect(output.x).toBeGreaterThanOrEqual(facts.right - 1);
        expect(Math.abs(output.y - facts.y)).toBeLessThanOrEqual(1);
      } else {
        expect(output.y).toBeGreaterThanOrEqual(facts.bottom - 1);
      }
    });
  }

  // AC5
  for (const [width, cpu] of [
    [700, false],
    [800, true],
  ] as const) {
    test(`at ${width} px the Computers panel ${cpu ? 'shows' : 'hides'} the CPU column and keeps name, slots and latency`, async ({ page }) => {
      await open(page, width);
      const panel = page.locator('app-computers-panel');
      await expect(panel.locator('.computers-table__name').first()).toBeVisible();
      await expect(panel.locator('.computers-table__head--slots')).toBeVisible();
      await expect(panel.locator('.computers-table__head--latency')).toBeVisible();
      if (cpu) await expect(panel.locator('.computers-table__head--cpu')).toBeVisible();
      else await expect(panel.locator('.computers-table__head--cpu')).toBeHidden();
    });
  }

  // AC6
  for (const [width, url] of [
    [320, '/settings'],
    [320, '/jobs/b2'],
    [1440, '/jobs/b2'],
  ] as const) {
    test(`at ${width} px the drawer at ${url} fits the viewport and scrolls inside`, async ({ page }) => {
      await open(page, width, url, 640);
      const drawer = page.locator('[role="dialog"]').first();
      await expect(drawer).toBeVisible();
      const b = (await drawer.boundingBox())!;
      expect(b.width).toBeLessThanOrEqual(width + 0.5);
      expect(b.height).toBeLessThanOrEqual(640 + 0.5);
      // The drawer's body is a scroll container of its own, so long content scrolls inside it, never the page.
      const scroller = await drawer.evaluate((el) =>
        [el, ...el.querySelectorAll('*')].some((e) => ['auto', 'scroll'].includes(getComputedStyle(e).overflowY) && e.clientHeight > 0),
      );
      expect(scroller).toBe(true);
      await expectNoPageScroll(page);
    });
  }
});
