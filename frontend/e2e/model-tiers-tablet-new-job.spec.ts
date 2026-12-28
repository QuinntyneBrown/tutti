// Traces to: L2-312, L2-300
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('select model tier in tablet New job and copy via Do again across 360, 768, 1280 px', async ({ page }) => {
  await stubApi(page);
  let submitted: Record<string, unknown> | null = null;
  await page.route('**/api/jobs/prev-1', (route) =>
    route.fulfill({
      json: {
        jobId: 'prev-1',
        status: 'Succeeded',
        createdBy: 'n-self',
        attemptCount: 1,
        cancelRequested: false,
        createdAt: '2026-12-28T09:00:00Z',
        completedAt: '2026-12-28T09:05:00Z',
        draft: {
          title: 'Nightly audit',
          prompt: 'Run nightly audit checks',
          modelTier: 'balanced',
          priority: 'normal',
          requiredCapabilities: [],
          dependsOn: [],
          maxAttempts: 3,
          pushBranch: false,
        },
      },
    }),
  );
  await page.route(/\/api\/jobs(\?.*)?$/, async (route) => {
    if (route.request().method() === 'POST') {
      submitted = route.request().postDataJSON();
      await route.fulfill({ status: 202, json: { jobId: 'new-tablet-1', status: 'Queued', deduplicated: false } });
      return;
    }
    await route.fulfill({
      json: {
        items: [
          {
            jobId: 'prev-1',
            title: 'Nightly audit',
            status: 'Succeeded',
            createdAt: '2026-12-28T09:00:00Z',
            completedAt: '2026-12-28T09:05:00Z',
            priority: 'normal',
          },
        ],
        total: 1,
      },
    });
  });

  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/tablet/new');

  const tierGroup = page.getByRole('radiogroup', { name: 'Model tier' });
  await expect(tierGroup.getByRole('radio', { name: 'Default' })).toHaveAttribute('aria-checked', 'true');

  // Verify touch target size at 768 px and 360 px without horizontal overflow.
  for (const width of [768, 360]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
  }
  await page.setViewportSize({ width: 1280, height: 800 });
  const box = (await tierGroup.getByRole('radio', { name: 'Frontier' }).boundingBox())!;
  expect(box.height).toBeGreaterThanOrEqual(56);

  // Do again copies draft.modelTier.
  await page.getByRole('button', { name: /Nightly audit/ }).click();
  await expect(tierGroup.getByRole('radio', { name: 'Balanced' })).toHaveAttribute('aria-checked', 'true');

  // Override to Deep Work and start job.
  await tierGroup.getByRole('radio', { name: 'Deep Work' }).click();
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
  await page.getByRole('button', { name: 'Start job' }).click();
  await expect(page).toHaveURL(/\/tablet\/jobs\/new-tablet-1$/);
  expect(submitted?.['modelTier']).toBe('deep-work');
});
