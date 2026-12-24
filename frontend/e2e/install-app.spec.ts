// Traces to: L2-266 (AC9, AC10): when Settings offers Install Tutti.
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { InstallSettingsPage } from './pages/install-settings';
import { stubApi } from './stub-api';

test.beforeEach(async ({ page }) => stubApi(page));

for (const outcome of ['accepted', 'dismissed'] as const) {
  test(`Install Tutti shows the browser's prompt once and goes when it is ${outcome}`, async ({ page }) => {
    const settings = new InstallSettingsPage(page);
    await settings.open();
    await expect(settings.button).toHaveCount(0);

    await settings.offer();
    await expect(settings.help).toBeVisible();
    await settings.button.focus();
    await page.keyboard.press(outcome === 'accepted' ? 'Enter' : 'Space');
    await expect(settings.button).toHaveAttribute('aria-busy', 'true');
    await expect(settings.button).toBeDisabled();
    expect(await settings.prompts()).toBe(1);

    await settings.answer(outcome);
    await expect(settings.button).toHaveCount(0);
    await expect(settings.help).toHaveCount(0);

    await settings.offer(); // the browser offers installation again
    await expect(settings.button).toBeEnabled();
  });
}

test('the option goes once the app is installed', async ({ page }) => {
  const settings = new InstallSettingsPage(page);
  await settings.open();
  await settings.offer();
  await expect(settings.button).toBeVisible();
  await settings.appInstalled();
  await expect(settings.button).toHaveCount(0);
  await expect(page.locator('tutti-install-app')).toHaveCount(0);
});

for (const mode of ['standalone', 'minimal-ui', 'fullscreen'] as const) {
  test(`an app running in ${mode} mode offers no install option`, async ({ page }) => {
    const settings = new InstallSettingsPage(page);
    await settings.runAsApp(mode);
    await settings.open();
    await settings.offer();
    await expect(page.locator('tutti-install-app')).toHaveCount(0);
  });
}

for (const colorScheme of ['dark', 'light'] as const) {
  test(`the option fits 320 px and passes axe, ${colorScheme}`, async ({ page }) => {
    await page.emulateMedia({ colorScheme });
    await page.setViewportSize({ width: 320, height: 720 });
    const settings = new InstallSettingsPage(page);
    await settings.open();
    await settings.offer();
    await settings.button.scrollIntoViewIfNeeded();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320);
    const axe = await new AxeBuilder({ page }).include('tutti-install-app').analyze();
    expect(axe.violations).toEqual([]);
  });
}

test("the theme colour of the browser's frame follows the chosen theme", async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.goto('/jobs');
  const colours = () =>
    page.locator('meta[name="theme-color"]').evaluateAll((all) => all.map((m) => `${m.getAttribute('content')} ${m.getAttribute('media')}`));
  expect(await colours()).toEqual(['#0e0d12 (prefers-color-scheme: dark)', '#f6f3ee (prefers-color-scheme: light)']);
  await page.getByRole('button', { name: /theme/i }).click();
  await expect.poll(colours).toEqual(['#f6f3ee (prefers-color-scheme: dark)', '#f6f3ee (prefers-color-scheme: light)']);
});
