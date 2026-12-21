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

  // L2-036 AC8 (MP SyncPill): the multicast group and the peers in sync, in the header.
  test('the header shows the sync pill', async ({ page }) => {
    await open(page, '/jobs');
    await expect(page.locator('tutti-top-bar tutti-sync-pill')).toHaveText('multicast 239.255.77.77:47700 · 1 peer in sync');
  });
});
