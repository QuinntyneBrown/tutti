// Traces to: L2-276 AC1, AC5
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('the owner chooses what follows when a step fails', async ({ page }) => {
  await stubApi(page);
  await page.addInitScript(() => {
    Object.defineProperty(window, 'LanguageModel', { value: undefined });
  });
  const sent: Record<string, unknown>[] = [];
  await page.route('**/api/workflows', async (route) => {
    if (route.request().method() === 'POST') {
      sent.push(route.request().postDataJSON().definition.cards[0]);
      return route.fulfill({ status: 400, json: { error: 'Stopped here.' } });
    }
    return route.fulfill({ json: [] });
  });
  await page.goto('/workflows/new');
  const choice = page.getByLabel('If this step fails');
  await expect(choice).toHaveValue('stop');
  await page.getByRole('textbox', { name: 'Prompt', exact: true }).fill('Check the links');
  const run = page.getByRole('button', { name: 'Run workflow', exact: true });
  await run.click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).not.toHaveProperty('onFailure');
  await choice.selectOption('Continue without it');
  await expect(page.getByText('Later steps run and are told what is missing.')).toBeVisible();
  await run.click();
  await expect.poll(() => sent.length).toBe(2);
  expect(sent[1]).toMatchObject({ onFailure: 'continue' });
});
