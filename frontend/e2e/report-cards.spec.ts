// Traces to L2-335 AC4
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

for (const entry of ['/jobs', '/tablet']) {
  test('open active reports from ' + entry, async ({ page }) => {
    await stubApi(page);
    await page.setViewportSize({ width: entry === '/jobs' ? 1280 : 768, height: 900 });
    await page.route('**/api/workflows/report-cards?controls=true', (route) =>
      route.fulfill({
        json: [
          {
            runId: 'r1',
            title: 'Studio build',
            active: true,
            status: 'Running',
            grade: 'D',
            updated: '2026-01-01T00:00:00Z',
            summary: 'Review the failed step.',
            completed: 6,
            remaining: 2,
            unassigned: 1,
            machines: [
              {
                id: 'm1',
                name: 'Studio',
                version: '1.2.3',
                status: 'online',
                completed: 6,
                remaining: 1,
              },
            ],
            failures: [
              { jobId: 'job', title: 'Build', machine: 'Studio', cause: 'timed out', issue: 431 },
            ],
          },
        ],
      }),
    );
    await page.goto(entry);
    await page.getByRole('link', { name: 'Report cards' }).click({ timeout: 3500 });
    await expect(page.getByText('Studio build')).toBeVisible();
    const download = page.waitForEvent('download');
    await page.getByRole('button', { name: 'Download JSON' }).click();
    expect((await download).suggestedFilename()).toBe('report-r1.json');
    await expect(page.getByText('1.2.3')).toBeVisible();
    await expect(page.getByText(/Tutti #431/)).toBeVisible();
    await expect(page.getByText(/Update overdue/)).toBeVisible();
    await expect(page.getByRole('link', { name: 'Open run' })).toHaveAttribute(
      'href',
      (entry === '/jobs' ? '' : '/tablet') + '/workflows/r1',
    );
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth),
    ).toBeTruthy();
  });
}

test('retry an unavailable report list and show the empty state', async ({ page }) => {
  await stubApi(page);
  let ready = false;
  await page.route('**/api/workflows/report-cards?controls=true', (route) =>
    route.fulfill(ready ? { json: [] } : { status: 503 }),
  );
  await page.goto('/workflows');
  await page.getByRole('link', { name: 'Report cards' }).click();
  await expect(page.getByText(/Could not load reports/)).toBeVisible();
  ready = true;
  await page.getByRole('button', { name: 'Retry' }).click();
  await expect(page.getByText('No active workflows.')).toBeVisible();
});
