import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

// L2-256 AC2–4
test('workflow repository picker accepts a pointer selection on a phone', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await stubApi(page);
  await page.route('**/api/workflows**', route => route.fulfill({ json: [] }));
  await page.route('**/api/github/repositories?owner=QuinntyneBrown', route =>
    route.fulfill({ json: { names: ['QuinntyneBrown/tutti', 'QuinntyneBrown/perche'] } }));
  await page.goto('/workflows/new');
  await page.locator('summary').filter({ hasText: /^Repository$/ }).click({ timeout: 5000 });
  const address = page.getByRole('combobox', { name: /Repository address/ });
  await address.fill('missing');
  await expect(page.getByText(/No matches. Paste/)).toBeVisible();
  await address.fill('TUT');
  await page.getByRole('option', { name: 'QuinntyneBrown/tutti' }).click();
  await expect(address).toHaveValue('https://github.com/QuinntyneBrown/tutti.git');
  await expect(address).toHaveAttribute('aria-expanded', 'false');
});
