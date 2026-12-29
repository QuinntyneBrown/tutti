// Traces to: L2-312
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('select model tier in New job dialog at 320 px and 1280 px', async ({ page }) => {
  await stubApi(page);
  let submitted: Record<string, unknown> | null = null;
  await page.route('**/api/node', (route) =>
    route.fulfill({
      json: {
        nodeId: 'n-self',
        name: "Ada's MacBook Pro",
        capabilities: ['agent:claude', 'tier:deep-work', 'agent:claude:tier:deep-work'],
        agents: [{ name: 'claude', installed: true, version: '2.1.4' }],
      },
    }),
  );
  await page.route('**/api/jobs', async (route) => {
    if (route.request().method() === 'POST') {
      submitted = route.request().postDataJSON();
      await route.fulfill({ status: 202, json: { jobId: 'j-tier-1', status: 'Queued', deduplicated: false } });
      return;
    }
    await route.fulfill({ json: [] });
  });

  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/jobs');
  await page.getByRole('button', { name: 'New job' }).click();

  const dialog = page.getByRole('dialog', { name: 'New job' });
  const tierGroup = dialog.getByRole('radiogroup', { name: 'Model tier' });
  await expect(tierGroup).toBeVisible();
  await expect(tierGroup.getByRole('radio', { name: 'Default' })).toHaveAttribute('aria-checked', 'true');

  // Select Frontier even without an advertised provider.
  await tierGroup.getByRole('radio', { name: 'Frontier' }).click();
  await expect(tierGroup.getByRole('radio', { name: 'Frontier' })).toHaveAttribute('aria-checked', 'true');
  await expect(dialog.getByText(/No online computer supports|provider configured/)).toHaveCount(0);

  // Changing the selection also stays quiet.
  await tierGroup.getByRole('radio', { name: 'Deep Work' }).click();
  await expect(dialog.getByText(/No online computer supports/)).toHaveCount(0);

  // Check mobile 320 px and light theme have no horizontal overflow.
  await page.setViewportSize({ width: 320, height: 720 });
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
  expect(await tierGroup.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);

  await dialog.getByLabel('Prompt').fill('Implement model tier selector');
  await dialog.getByRole('button', { name: 'Queue job' }).click();
  await expect(dialog).toBeHidden();
  expect(submitted?.['modelTier']).toBe('deep-work');
});
