// Traces to: L2-313
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('override model tier per job card with canvas tag and hide on pause cards', async ({ page }) => {
  await stubApi(page);
  let runBody: Record<string, unknown> | null = null;
  await page.route('**/api/workflows', async (route) => {
    if (route.request().method() === 'POST') {
      runBody = route.request().postDataJSON();
      const definition = (runBody as { definition: Record<string, unknown> }).definition;
      await route.fulfill({
        status: 202,
        json: { id: 'wf-card-1', status: 'Queued', createdAt: '2026-12-28T10:00:00Z', jobs: [], definition },
      });
      return;
    }
    await route.fulfill({ json: [] });
  });

  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/workflows/new');

  const details = page.locator('.workflow__details');
  const cardTier = details.getByLabel('Model tier');
  await expect(cardTier).toHaveValue('');
  await cardTier.selectOption('fast');
  await expect(page.locator('.workflow-card__tier')).toHaveText('Fast');

  // Add a Pause card -> Model tier selector is hidden.
  await page.getByRole('button', { name: 'Add pause' }).click();
  await expect(details.getByLabel('Model tier')).toHaveCount(0);

  // Fill both cards and run.
  await page.getByLabel('Instructions').fill('Check fast step output');
  await page.locator('.workflow-card__face').first().click();
  await page.getByLabel('Prompt').fill('Run quick lint');
  await page.getByRole('button', { name: 'Run workflow' }).click();
  await expect(page).toHaveURL(/\/workflows\/wf-card-1$/);
  const cards = (runBody as { definition: { cards: { modelTier?: string }[] } }).definition.cards;
  expect(cards[0].modelTier).toBe('fast');
  expect(cards[1].modelTier).toBeUndefined();
});
