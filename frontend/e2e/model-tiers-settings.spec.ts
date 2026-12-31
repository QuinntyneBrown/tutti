// Traces to: L2-311
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('configure, clear, reset and validate per-provider model tiers at 320 px and 1280 px', async ({ page }) => {
  await stubApi(page);
  let savedBody: Record<string, unknown> | null = null;
  let rejectOnce = true;

  await page.route('**/api/node/settings', async (route) => {
    if (route.request().method() === 'PUT') {
      savedBody = route.request().postDataJSON();
      if (rejectOnce) {
        rejectOnce = false;
        await route.fulfill({
          status: 400,
          json: {
            status: 400,
            errors: { 'agents[0].tiers.frontier': ['Must be text of at most 128 characters.'] },
          },
        });
        return;
      }
      await route.fulfill({ json: savedBody });
      return;
    }
    await route.fulfill({
      json: {
        name: "Ada's MacBook Pro",
        slots: 2,
        accepting: true,
        labels: [],
        agents: [
          {
            name: 'claude',
            defaultModel: 'sonnet',
            timeoutSeconds: null,
            tiers: { frontier: 'Astra', 'deep-work': 'Opus', balanced: 'Sonnet', fast: 'Haiku' },
            defaultTiers: { frontier: 'Astra', 'deep-work': 'Opus', balanced: 'Sonnet', fast: 'Haiku' },
          },
          {
            name: 'copilot',
            defaultModel: null,
            timeoutSeconds: null,
            tiers: { frontier: null, 'deep-work': null, balanced: null, fast: null },
            defaultTiers: { frontier: null, 'deep-work': null, balanced: null, fast: null },
          },
        ],
      },
    });
  });

  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/settings');

  await page.getByLabel('Advanced settings for claude').click();
  const claudeTiers = page.getByRole('group', { name: 'claude model tiers' });
  await expect(claudeTiers.getByLabel('Frontier')).toHaveValue('Astra');
  await expect(claudeTiers.getByLabel('Deep Work')).toHaveValue('Opus');
  await expect(claudeTiers.getByLabel('Balanced')).toHaveValue('Sonnet');
  await expect(claudeTiers.getByLabel('Fast')).toHaveValue('Haiku');
  await expect(claudeTiers.getByRole('button', { name: 'Reset to defaults' })).toHaveCount(0);

  // Edit Frontier and clear Fast, trigger 400 validation error inline.
  await claudeTiers.getByLabel('Frontier').fill('Astra-custom');
  await claudeTiers.getByLabel('Fast').fill('');
  await expect(claudeTiers.getByRole('button', { name: 'Reset to defaults' })).toBeVisible();
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(claudeTiers.getByText('Must be text of at most 128 characters.')).toBeVisible();
  await expect(claudeTiers.getByLabel('Frontier')).toHaveValue('Astra-custom');

  // Check mobile 320 px layout and light theme have no horizontal overflow.
  await page.setViewportSize({ width: 320, height: 720 });
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
  expect(await claudeTiers.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);

  // Save succeeds with the edited/cleared tiers.
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page).toHaveURL(/\/jobs$/);
  const agents = (savedBody as { agents: { name: string; tiers?: Record<string, string | null> }[] }).agents;
  expect(agents[0].tiers).toEqual({
    frontier: 'Astra-custom',
    'deep-work': 'Opus',
    balanced: 'Sonnet',
    fast: null,
  });
});
