// Traces to L2-335 AC4, AC7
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
    await expect(page.getByRole('table')).toHaveCount(0);
    const row = page.getByRole('link', { name: /Studio build/ });
    await expect(row).toContainText('6 of 9 completed', { timeout: 3000 });
    await row.click();
    await expect(page).toHaveURL(/report-cards\/r1$/);
    await page.reload();
    await expect(page.getByRole('heading', { name: 'Studio build' })).toBeVisible();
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
    await page.getByRole('link', { name: /All report cards/ }).click();
    await expect(row).toBeVisible();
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

test('a missing report has a way back on phones', async ({ page }) => {
  await stubApi(page);
  await page.setViewportSize({ width: 360, height: 800 });
  await page.route('**/api/workflows/report-cards?controls=true', (route) =>
    route.fulfill({ json: [] }),
  );
  await page.goto('/report-cards/expired');
  await expect(page.getByRole('heading', { name: 'Report unavailable' })).toBeVisible({
    timeout: 3000,
  });
  await page.getByRole('link', { name: /All report cards/ }).click();
  await expect(page.getByText('No active workflows.')).toBeVisible();
});

test('compare active and recent runs with long names on a phone', async ({ page }) => {
  await stubApi(page);
  const title = 'Release-' + 'x'.repeat(80);
  const card = {
    title,
    updated: new Date(),
    grade: 'A',
    completed: 3,
    remaining: 0,
    cancelled: 0,
    failures: [],
    summary: 'All jobs finished.',
    machines: [
      { id: 'm', name: title, status: 'online', version: '1.2.3', completed: 3, remaining: 0 },
    ],
    controls: { jobs: [{ id: 'j', title, status: 'Succeeded' }] },
  };
  await page.route('**/api/workflows/report-cards?controls=true', (route) =>
    route.fulfill({
      json: [
        { ...card, runId: 'past', status: 'Completed', active: false },
        {
          ...card,
          runId: 'now',
          status: 'Running',
          active: true,
          remaining: 2,
          title: 'Studio build',
        },
      ],
    }),
  );
  await page.setViewportSize({ width: 360, height: 800 });
  await page.goto('/report-cards');
  const rows = page.getByRole('link').filter({ hasText: /completed/i });
  await expect(rows.first()).toContainText('Studio build');
  await expect(rows.last()).toContainText(title);
  const fits = () => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth);
  expect(await fits()).toBeTruthy();
  await rows.last().click();
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
  await expect(page.getByRole('columnheader', { name: 'Version' })).toHaveCSS(
    'white-space',
    'nowrap',
  );
  expect(await fits()).toBeTruthy();
});
