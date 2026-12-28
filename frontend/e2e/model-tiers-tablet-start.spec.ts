// Traces to: L2-313, L2-301
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('select model tier when starting a saved workflow in tablet mode including short landscape', async ({ page }) => {
  await stubApi(page);
  let submitted: Record<string, unknown> | null = null;
  await page.route('**/api/workflows/templates/tpl-1', (route) =>
    route.fulfill({
      json: {
        id: 'tpl-1',
        revision: 1,
        definition: {
          title: 'Invoice export',
          modelTier: 'balanced',
          cards: [{ id: 1, x: 40, y: 60, title: 'Export', prompt: 'Export invoices', after: [] }],
        },
      },
    }),
  );
  await page.route('**/api/workflows/templates', (route) =>
    route.fulfill({
      json: [{ id: 'tpl-1', revision: 1, title: 'Invoice export', count: 1 }],
    }),
  );
  await page.route('**/api/workflows', async (route) => {
    if (route.request().method() === 'POST') {
      submitted = route.request().postDataJSON();
      const definition = (submitted as { definition: Record<string, unknown> }).definition;
      await route.fulfill({
        status: 202,
        json: { id: 'run-tab-wf-1', status: 'Queued', createdAt: '2026-12-28T10:00:00Z', jobs: [], definition },
      });
      return;
    }
    await route.fulfill({ json: [] });
  });
  await page.route('**/api/workflows/run-tab-wf-1', (route) =>
    route.fulfill({
      json: {
        id: 'run-tab-wf-1',
        status: 'Queued',
        createdAt: '2026-12-28T10:00:00Z',
        jobs: [],
        definition: {
          title: 'Invoice export',
          modelTier: 'frontier',
          cards: [{ id: 1, x: 40, y: 60, title: 'Export', prompt: 'Export invoices', after: [] }],
        },
      },
    }),
  );

  await page.setViewportSize({ width: 844, height: 390 });
  await page.goto('/tablet/workflows?show=start');

  await page.getByRole('button', { name: /Invoice export/ }).click();
  const dialog = page.getByRole('dialog', { name: /Start/ });
  const tierGroup = dialog.getByRole('radiogroup', { name: 'Model tier' });
  await expect(tierGroup.getByRole('radio', { name: 'Balanced' })).toHaveAttribute('aria-checked', 'true');

  // Override tier and confirm Start remains reachable on short 844x390 landscape screen.
  await tierGroup.getByRole('radio', { name: 'Frontier' }).click();
  const startBtn = dialog.getByRole('button', { name: 'Start' });
  await startBtn.scrollIntoViewIfNeeded();
  await expect(startBtn).toBeVisible();
  await startBtn.click();

  await expect(page).toHaveURL(/\/tablet\/workflows\/run-tab-wf-1$/);
  expect((submitted as { definition: { modelTier?: string } }).definition.modelTier).toBe('frontier');
});
