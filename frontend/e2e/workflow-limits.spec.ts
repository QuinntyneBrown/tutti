// Traces to: L2-282 AC1
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('the owner limits a run before starting it', async ({ page }) => {
  await stubApi(page);
  await page.addInitScript(() => {
    Object.defineProperty(window, 'LanguageModel', { value: undefined });
  });
  const sent: Record<string, unknown>[] = [];
  await page.route('**/api/workflows', async (route) => {
    if (route.request().method() === 'POST') {
      sent.push(route.request().postDataJSON().definition);
      return route.fulfill({ status: 400, json: { error: 'Stopped here.' } });
    }
    return route.fulfill({ json: [] });
  });
  await page.goto('/workflows/new');
  await page.getByRole('textbox', { name: 'Prompt', exact: true }).fill('Check the links');
  const run = page.getByRole('button', { name: 'Run workflow', exact: true });
  await run.click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).not.toHaveProperty('unattended');

  const limits = page.getByRole('region', { name: 'Limits' });
  if (!(await limits.isVisible())) await page.getByText('Unattended run', { exact: true }).click();
  const hours = limits.getByLabel('Elapsed time in hours');
  await hours.fill('0');
  await expect(limits.getByText('Enter a number above 0, or leave it empty.')).toBeVisible();
  await hours.fill('1.5');
  await run.click();
  await expect.poll(() => sent.length).toBe(2);
  expect(sent[1]).toMatchObject({ unattended: { limits: { elapsedHours: 1.5 } } });
});
