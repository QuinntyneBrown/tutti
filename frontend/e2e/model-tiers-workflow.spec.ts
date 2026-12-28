// Traces to: L2-313
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('select workflow default model tier for readiness, run, and display on run', async ({ page }) => {
  await stubApi(page);
  let previewBody: Record<string, unknown> | null = null;
  let runBody: Record<string, unknown> | null = null;

  await page.route('**/api/diagnostics/preview*', async (route) => {
    previewBody = route.request().postDataJSON();
    await route.fulfill({ json: { now: 1, dependent: 0, eligibleLater: 0, cards: [] } });
  });
  await page.route('**/api/workflows', async (route) => {
    if (route.request().method() === 'POST') {
      runBody = route.request().postDataJSON();
      const definition = (runBody as { definition: Record<string, unknown> }).definition;
      await route.fulfill({
        status: 202,
        json: { id: 'wf-tier-1', status: 'Queued', createdAt: '2026-12-28T10:00:00Z', jobs: [], definition },
      });
      return;
    }
    await route.fulfill({ json: [] });
  });
  await page.route('**/api/workflows/wf-tier-1', (route) =>
    route.fulfill({
      json: {
        id: 'wf-tier-1',
        status: 'Succeeded',
        createdAt: '2026-12-28T10:00:00Z',
        jobs: [],
        definition: {
          title: 'Release workflow',
          modelTier: 'frontier',
          cards: [{ id: 1, x: 40, y: 60, title: 'Plan', prompt: 'Plan the release', after: [] }],
        },
      },
    }),
  );

  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/workflows/new');

  const tierSelect = page.getByLabel('Model tier');
  await expect(tierSelect).toHaveValue('');
  await tierSelect.selectOption('frontier');

  await page.getByRole('button', { name: 'Check readiness' }).click();
  await expect(page.getByText(/1 can start now/)).toBeVisible();
  expect(previewBody?.['modelTier']).toBe('frontier');

  await page.getByLabel('Prompt').fill('Plan the release');
  await page.setViewportSize({ width: 320, height: 720 });
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);

  await page.getByRole('button', { name: 'Run workflow' }).click();
  await expect(page).toHaveURL(/\/workflows\/wf-tier-1$/);
  expect((runBody as { definition: { modelTier?: string } }).definition.modelTier).toBe('frontier');
  await expect(page.getByText('Model tier: Frontier')).toBeVisible();
});
