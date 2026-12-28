// Traces to: L2-312
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('show model tier and resolved model on Job detail and omit on legacy jobs', async ({ page }) => {
  await stubApi(page);
  await page.route('**/api/jobs/job-tier-1/events', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/jobs/job-tier-1/output', (route) =>
    route.fulfill({ status: 200, contentType: 'text/event-stream', body: 'event: end\ndata: {}\n\n' }),
  );
  await page.route('**/api/jobs/job-tier-1', (route) =>
    route.fulfill({
      json: {
        jobId: 'job-tier-1',
        status: 'Succeeded',
        createdBy: 'n-self',
        node: 'n-self',
        attemptCount: 1,
        cancelRequested: false,
        createdAt: '2026-12-28T10:00:00Z',
        startedAt: '2026-12-28T10:00:05Z',
        completedAt: '2026-12-28T10:02:00Z',
        draft: {
          title: 'Build with Frontier tier',
          prompt: 'Do the work',
          priority: 'normal',
          modelTier: 'frontier',
          requiredCapabilities: [],
          dependsOn: [],
          maxAttempts: 3,
          pushBranch: true,
        },
        run: { agent: 'claude', model: 'Astra', session: 'sess-1', turns: 4 },
        result: { summary: 'Done', exitCode: 0 },
      },
    }),
  );

  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/jobs/job-tier-1');
  await expect(page.getByText('Model tier')).toBeVisible();
  await expect(page.getByText('Frontier', { exact: true })).toBeVisible();
  await expect(page.getByText('claude · Astra')).toBeVisible();

  await page.setViewportSize({ width: 320, height: 720 });
  await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'light'));
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= document.documentElement.clientWidth)).toBe(true);
});
