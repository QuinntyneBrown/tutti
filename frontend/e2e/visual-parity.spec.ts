// Traces to: L2-035, L2-036 AC8, L2-040. Visual parity with the Magic Patterns design (issue 085):
// one scrim under a dialog opened from a drawer, dialog body spacing, choice card type and the sync pill.
import { expect, test, type Locator, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

async function open(page: Page, url: string, factory?: null) {
  await page.setViewportSize({ width: 1280, height: 900 });
  await stubApi(page, factory === null ? { factory: null } : {});
  await page.goto(url);
}

const top = (l: Locator) => l.evaluate((el) => el.getBoundingClientRect().top);
const bottom = (l: Locator) => l.evaluate((el) => el.getBoundingClientRect().bottom);
const background = (l: Locator) => l.evaluate((el) => getComputedStyle(el).backgroundColor);
const TRANSPARENT = 'rgba(0, 0, 0, 0)';

test.describe('Visual parity with Magic Patterns', () => {
  // MP LeaveFactoryDialog and AcceptJobsDialog: the page is dimmed once, by the dialog's scrim.
  test('a dialog opened from the Settings drawer dims the page once', async ({ page }) => {
    await open(page, '/settings');
    const drawer = page.locator('.drawer');
    await expect(drawer).toBeVisible();
    expect(await background(drawer)).not.toBe(TRANSPARENT);

    await page.getByRole('button', { name: 'Leave factory' }).click();
    const dialog = page.locator('.dialog');
    await expect(dialog).toBeVisible();
    expect(await background(dialog)).not.toBe(TRANSPARENT);
    await expect.poll(() => background(drawer)).toBe(TRANSPARENT);

    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    await expect.poll(() => background(drawer)).not.toBe(TRANSPARENT);
  });

  // MP Welcome Create and Join dialogs: `flex flex-col gap-4`, so fields stack 16 px apart.
  test('the Create a factory dialog stacks its body 16 px apart', async ({ page }) => {
    await open(page, '/welcome', null);
    await page.getByRole('button', { name: 'Create a factory' }).first().click();
    const form = page.locator('.dialog form.form');
    await expect(form).toBeVisible();
    const field = form.locator('tutti-form-field').first();
    const text = form.locator('tutti-dialog-text').first();
    // Polled: the panel scales in, so boxes settle a frame or two after it shows.
    await expect.poll(async () => Math.round((await top(text)) - (await bottom(field)))).toBe(16);
    // MP text-sm: the paragraph is 14 px on 20 px.
    expect(await text.locator('p').first().evaluate((el) => [getComputedStyle(el).fontSize, getComputedStyle(el).lineHeight])).toEqual(['14px', '20px']);
  });

  // MP NewJobDialog: `flex flex-col gap-5`, so its fields stay 20 px apart.
  test('the New job dialog stacks its fields 20 px apart', async ({ page }) => {
    await page.addInitScript(() => localStorage.setItem('tutti.manualJobKind', 'true'));
    await open(page, '/jobs');
    await page.getByRole('button', { name: 'New job' }).click();
    await page.getByRole('button', { name: 'More options' }).click();
    const fields = page.locator('.dialog form.form > tutti-form-field');
    await expect(fields.first()).toBeVisible();
    await expect.poll(async () => Math.round((await top(fields.nth(1))) - (await bottom(fields.nth(0))))).toBe(20);
  });

  // MP Welcome cards: the title is text-base (16 px on 24 px), the text text-sm (14 px on 20 px).
  test('the welcome choice cards set their title on 24 px and their text on 20 px', async ({ page }) => {
    await open(page, '/welcome', null);
    const title = page.locator('.choice-cards__title').first();
    await expect(title).toBeVisible();
    expect(await title.evaluate((el) => getComputedStyle(el).lineHeight)).toBe('24px');
    const text = page.locator('.choice-cards__text').first();
    expect(await text.evaluate((el) => [getComputedStyle(el).fontSize, getComputedStyle(el).lineHeight])).toEqual(['14px', '20px']);
  });

  // MP AcceptJobsDialog: each point is text-sm, 14 px on 20 px.
  test('the consent dialog sets its points on 20 px', async ({ page }) => {
    await open(page, '/settings');
    await page.getByRole('switch').first().click();
    await page.getByRole('switch').first().click();
    const text = page.locator('.consent-list__text').first();
    await expect(text).toBeVisible();
    expect(await text.evaluate((el) => [getComputedStyle(el).fontSize, getComputedStyle(el).lineHeight])).toEqual(['14px', '20px']);
  });

  // L2-036 AC8, AC9 (MP SyncPill & Wi-Fi): multicast group, Wi-Fi name and peers in sync in the header.
  test('the header shows the sync pill and Wi-Fi name', async ({ page }) => {
    await open(page, '/jobs');
    await expect(page.locator('tutti-top-bar tutti-sync-pill')).toHaveText('multicast 239.255.77.77:47700 · 1 peer in sync');
    await expect(page.locator('tutti-top-bar .topbar__network')).toHaveText('Harbour Labs 5G');
  });

  // L2-035 AC5 (MP Welcome): multicast group and Wi-Fi name in the listen line.
  test('the welcome page shows the multicast group and Wi-Fi name', async ({ page }) => {
    await open(page, '/welcome', null);
    await expect(page.locator('.nearby__listen')).toHaveText('listening on 239.255.77.77:47700 · Harbour Labs 5G');
  });

  // L2-039 AC6 (MP Computers panel): CPU meter and latency bars for this computer and peers.
  test('the Computers panel renders CPU meters and peer latency bars', async ({ page }) => {
    await open(page, '/jobs');
    const rows = page.locator('.computers-table__row');
    await expect(rows).toHaveCount(2);
    await expect(rows.nth(0).locator('.meter__value')).toHaveText('69%');
    await expect(rows.nth(0).locator('.computers-table__cell--latency')).toHaveText('local');
    await expect(rows.nth(1).locator('.meter__value')).toHaveText('86%');
    await expect(rows.nth(1).locator('.computers-table__cell--latency')).toContainText('3ms');
  });

  // L2-038 AC6, AC7 (MP Job Detail): shortened repository label and content-tinted output log lines.
  test('the job page shortens the repository and tints output lines by content', async ({ page }) => {
    await open(page, '/jobs/b2');
    const repo = page.locator('dt', { hasText: 'Repository' }).locator('+ dd');
    await expect(repo).toHaveText('harbourlabs/ledger-api @ main');
    await expect(page.locator('.output-log__text--strong')).toHaveText('Created src/Ledger.Api/Invoices/InvoiceCsvExporter.cs');
    await expect(page.locator('.output-log__text--ok')).toHaveText('Passed! 128 tests');
    await expect(page.locator('.output-log__text--failed')).toHaveText('Failed WebhookRetryTests.BacksOffExponentially [4 s]');
  });

  // L2-036 AC10, L2-055, L2-056 (issue 086): dark, light and 375 px phone parity without horizontal overflow.
  test('factory, job detail and welcome stay within the viewport in dark, light and 375 px phone layouts', async ({ page }) => {
    for (const width of [1280, 375]) {
      await page.setViewportSize({ width, height: 844 });
      for (const theme of ['dark', 'light'] as const) {
        await page.addInitScript((t) => localStorage.setItem('tutti-theme', t), theme);
        for (const [url, factory] of [
          ['/jobs', undefined],
          ['/jobs/b2', undefined],
          ['/welcome', null],
        ] as const) {
          await stubApi(page, factory === null ? { factory: null } : {});
          await page.goto(url);
          await expect(page.locator('main')).toBeVisible();
          const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
          expect(overflow, `${url} at ${width}px (${theme})`).toBeLessThanOrEqual(1);
        }
      }
    }
  });
});
