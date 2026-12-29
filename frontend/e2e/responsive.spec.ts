// Traces to: L2-055 (AC1-AC7), L2-063 AC6, L2-059 AC8, L2-076 AC8, L2-077 AC6, L2-078. The real app in Chromium at each breakpoint, with the node's API stubbed.
import { expect, test, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { CLIENT_JOBS, KEY_JOB, stubApi } from './stub-api';

async function open(page: Page, width: number, url = '/jobs', height = 900) {
  await page.setViewportSize({ width, height });
  await stubApi(page);
  await page.goto(url);
  await expect(page.locator(url.startsWith('/jobs/') ? '.job-detail__grid' : '.job-list__row').first()).toBeVisible();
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
    [960, false],
  ] as const) {
    test(`at ${width} px the job's page shows details and output ${side ? 'side by side' : 'stacked'}`, async ({ page }) => {
      await open(page, width, '/jobs/b2');
      const facts = await box(page, '.job-detail__column');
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
    [1440, '/settings'],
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

  // L2-055: the job's page works from 320 px without the page scrolling sideways.
  for (const width of [320, 375, 2560]) {
    test(`at ${width} px the job's page never scrolls sideways`, async ({ page }) => {
      await open(page, width, '/jobs/g7');
      await expect(page.locator('.job-detail__sender-name')).toBeVisible();
      await expectNoPageScroll(page);
    });
  }

  // AC7. A workflow may leave a long JSON result and prompt above its downloads.
  for (const scheme of ['dark', 'light'] as const) {
    test(`long job results and prompts stay inside the page (${scheme})`, async ({ page }) => {
      const summary = JSON.stringify({ report: 'a'.repeat(600) });
      const prompt = 'Check the following file.\nreports/' + 'b'.repeat(500) + '.json';
      const branch = 'tutti/' + 'c'.repeat(200);
      const job = { ...KEY_JOB, draft: { prompt }, result: { summary, branch, exitCode: 0 } };
      await page.emulateMedia({ colorScheme: scheme });
      await page.setViewportSize({ width: 320, height: 780 });
      await stubApi(page, { jobs: [job] });
      await page.route('**/api/jobs/i9/artifacts', (route) =>
        route.fulfill({ json: [{ jobId: job.jobId, title: job.title, files: [{ id: 'data', name: 'result.json', size: 1246 }] }] }),
      );
      await page.goto('/jobs/i9');
      const download = page.getByRole('button', { name: 'Download result.json' });
      await expect(download).toBeVisible();
      await expect(page.getByText(summary, { exact: true })).toBeVisible();
      await expect(page.getByText(branch, { exact: true })).toBeVisible();
      await expectNoPageScroll(page);
      await page.locator('.job-detail__prompt-summary').click();
      const body = page.locator('.job-detail__prompt-text');
      await expect(body).toHaveJSProperty('textContent', prompt);
      await expect(body).toHaveCSS('white-space', 'pre-wrap');
      for (const width of [320, 375, 768, 992, 1280, 2560]) {
        await page.setViewportSize({ width, height: 780 });
        await expectNoPageScroll(page);
        const overflow = await page.locator('.facts__value, .job-detail__prompt-text').evaluateAll(
          (blocks) => blocks.some((el) => el.scrollWidth > el.clientWidth + 1),
        );
        expect(overflow).toBe(false);
        await download.scrollIntoViewIfNeeded();
        await expect(download).toBeInViewport();
      }
    });
  }

  // L2-066 AC6: the reasons a job's output didn't match its schema wrap; the page never scrolls sideways.
  for (const width of [320, 1280]) {
    test(`at ${width} px the Output schema section lists why the output didn't match`, async ({ page }) => {
      await open(page, width, '/jobs/h8');
      const section = page.getByRole('region', { name: 'Output schema' });
      await expect(section).toContainText("Didn't match");
      await expect(section.getByRole('list', { name: "Why it didn't match" }).getByRole('listitem')).toHaveCount(2);
      await expectNoPageScroll(page);
    });
  }

  // L2-063 AC6: under 576 px a client's name is cut with an ellipsis, never wrapping the row, in either theme.
  for (const scheme of ['dark', 'light'] as const) {
    test(`under 576 px a client's name is cut with an ellipsis instead of wrapping the row (${scheme})`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await open(page, 375, '/jobs');
      const row = (title: string) => page.locator('.job-list__row').filter({ has: page.locator('.job-list__title', { hasText: new RegExp(`^${title}$`) }) });
      const long = row(CLIENT_JOBS[1].title);
      const plain = row('Fix flaky test LedgerSyncTests.Retry'); // a row with a second line too
      const sub = long.locator('.job-list__sub');
      await expect(sub).toContainText(CLIENT_JOBS[1].client!.name);
      const cut = await sub.evaluate((el) => ({
        overflow: getComputedStyle(el).textOverflow,
        wraps: getComputedStyle(el).whiteSpace !== 'nowrap',
        cut: el.scrollWidth > el.clientWidth,
      }));
      expect(cut).toEqual({ overflow: 'ellipsis', wraps: false, cut: true });
      expect(Math.round((await long.boundingBox())!.height)).toBe(Math.round((await plain.boundingBox())!.height));
      await expectNoPageScroll(page);
      const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze();
      expect(results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical').map((v) => v.id)).toEqual([]);
    });
  }

  // L2-059 AC8: the Clients section and the token dialog under 576 px, in either theme.
  for (const scheme of ['dark', 'light'] as const) {
    test(`under 576 px the Clients section keeps name and status, and the token wraps beside Copy (${scheme})`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await page.setViewportSize({ width: 320, height: 700 });
      await stubApi(page);
      await page.goto('/settings/clients');
      const row = page.locator('tbody tr').first();
      await expect(row).toBeVisible();
      await expectNoPageScroll(page);
      await expect(row.locator('.clients__name')).toBeVisible();
      await expect(row.locator('tutti-token-status')).toBeVisible();
      await expect(row.locator('.clients__used-short')).toHaveText(/^(Used .+|Never used)$/);
      await expect(page.locator('th.clients__col-used')).toBeHidden();
      await expect(page.locator('th.clients__col-created')).toBeHidden();
      // The tabs stand in for the side nav.
      await expect(page.locator('.settings-layout__tabs')).toBeVisible();
      await expect(page.locator('.settings-layout__nav')).toBeHidden();

      await page.getByRole('button', { name: 'New client' }).click();
      await page.getByRole('textbox', { name: 'Name' }).fill('Build script');
      await page.getByRole('button', { name: 'Create token' }).click();
      const dialog = page.getByRole('dialog', { name: 'Token for “Build script”' });
      await expect(dialog).toBeVisible();
      const value = (await dialog.locator('.client-token__value').boundingBox())!;
      const panel = (await dialog.boundingBox())!;
      expect(value.x + value.width).toBeLessThanOrEqual(panel.x + panel.width);
      expect(value.height).toBeGreaterThan(24); // it wraps onto more lines rather than overflowing
      await expect(dialog.getByRole('button', { name: 'Copy' })).toBeInViewport();
      await expectNoPageScroll(page);
    });
  }

  // L2-076 AC8: the Network section under 576 px, in either theme.
  for (const scheme of ['dark', 'light'] as const) {
    test(`under 576 px the Network section wraps the address and keeps Copy and the switch on screen (${scheme})`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await page.setViewportSize({ width: 320, height: 700 });
      await stubApi(page, { network: { homeNetwork: true } });
      await page.goto('/settings/network');
      await expect(page.getByText('Harbour Labs 5G can send jobs')).toBeVisible();
      await expectNoPageScroll(page);
      const copy = (await page.getByRole('button', { name: 'Copy address' }).boundingBox())!;
      const toggle = (await page.getByRole('switch', { name: 'Home-network access' }).boundingBox())!;
      expect(copy.x + copy.width).toBeLessThanOrEqual(320);
      expect(toggle.x + toggle.width).toBeLessThanOrEqual(320);
      await expect(page.getByRole('tab', { name: 'Network' }).or(page.getByRole('link', { name: 'Network' })).first()).toBeVisible();
    });
  }

  // L2-078: at 320 px the drawer's origins cut long values, and Add stays beside the field.
  test('at 320 px a client drawer keeps its origins, the field and Add on screen', async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 700 });
    await stubApi(page);
    await page.goto('/settings/clients');
    await page.getByRole('button', { name: /^Manage Kitchen tablet app/ }).click();
    const list = page.getByRole('list', { name: 'Allowed origins' });
    await expect(list).toBeVisible();
    await expectNoPageScroll(page);
    for (const control of [page.getByRole('button', { name: 'Add', exact: true }), page.getByRole('button', { name: 'Remove https://kitchen.local:5173' })]) {
      await control.scrollIntoViewIfNeeded();
      const box = (await control.boundingBox())!;
      expect(box.x + box.width).toBeLessThanOrEqual(320);
    }
  });

  // L2-077 AC6: under 576 px the trust tabs scroll sideways inside their bar, and nothing else does.
  for (const scheme of ['dark', 'light'] as const) {
    test(`under 576 px the Trust the certificate tabs scroll inside their bar and the page doesn't (${scheme})`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme });
      await page.setViewportSize({ width: 320, height: 700 });
      await stubApi(page);
      await page.goto('/settings/network');
      const devices = page.getByRole('tablist', { name: 'Device' });
      await expect(devices).toBeVisible();
      const bar = await devices.evaluate((el) => ({ scroll: el.scrollWidth, width: el.clientWidth, overflow: getComputedStyle(el).overflowX }));
      expect(bar.scroll).toBeGreaterThan(bar.width);
      expect(bar.overflow).toBe('auto');
      await expectNoPageScroll(page);
      await page.getByRole('tab', { name: 'Computers' }).click();
      await expect(page.getByRole('button', { name: 'Copy Linux commands' })).toBeVisible();
      await expectNoPageScroll(page);
      await page.getByRole('tab', { name: 'Python' }).click();
      const copyCode = (await page.getByRole('button', { name: 'Copy Python code' }).boundingBox())!;
      expect(copyCode.x + copyCode.width).toBeLessThanOrEqual(320);
      await expectNoPageScroll(page);
      const fingerprint = (await page.getByRole('button', { name: 'Copy fingerprint' }).boundingBox())!;
      expect(fingerprint.x + fingerprint.width).toBeLessThanOrEqual(320);
    });
  }

  test('from 992 px the Settings sections sit down the left and the table shows every column', async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 800 });
    await stubApi(page);
    await page.goto('/settings/clients');
    await expect(page.locator('tbody tr').first()).toBeVisible();
    await expect(page.locator('.settings-layout__nav')).toBeVisible();
    await expect(page.locator('.settings-layout__tabs')).toBeHidden();
    await expect(page.locator('th.clients__col-created')).toBeVisible();
    await expect(page.locator('th.clients__col-used')).toBeVisible();
    await expect(page.locator('.clients__used-short').first()).toBeHidden();
  });
});


// L2-055 AC8
for (const width of [991, 992, 1440]) {
  test(`Tutti header follows the desktop breakpoint at ${width}px`, async ({ page }) => {
    await open(page, width, '/jobs/b2', 400);
    const bar = page.locator('.page-layout__bar');
    await page.evaluate(() => window.scrollBy(0, 200));
    expect(await page.evaluate(() => scrollY)).toBeGreaterThan(0);
    const top = await bar.evaluate(el => el.getBoundingClientRect().top);
    if (width >= 992) expect(top).toBe(0);
    else expect(top).toBeLessThan(0);
  });
}
