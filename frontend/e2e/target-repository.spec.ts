// Traces to: L2-308
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('the job page links the target repository and fits a phone', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 720 });
  await stubApi(page);
  await page.route('**/api/jobs/t1', (route) =>
    route.fulfill({
      json: {
        jobId: 't1', status: 'Queued', createdBy: 'here', attemptCount: 0, cancelRequested: false,
        createdAt: '2026-12-27T14:00:00Z', targetRepository: 'QuinntyneBrown/a-repository-with-a-rather-long-name',
        draft: {
          kind: 'design', title: 'Refresh the README', prompt: 'Work in C:\\projects\\tutti-bot', priority: 'normal',
          repository: null, requiredCapabilities: [], dependsOn: [], maxAttempts: 3, pushBranch: false,
        },
      },
    }),
  );
  await page.route('**/api/jobs/t1/events', (route) => route.fulfill({ json: [] }));
  await page.goto('/jobs/t1');

  const link = page.getByRole('link', { name: 'QuinntyneBrown/a-repository-with-a-rather-long-name' });
  await expect(link).toHaveAttribute('href', 'https://github.com/QuinntyneBrown/a-repository-with-a-rather-long-name');
  await expect(link).toHaveAttribute('target', '_blank');
  await link.focus();
  await expect(link).toBeFocused();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320);
});
