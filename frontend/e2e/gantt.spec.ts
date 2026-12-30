// Traces to L2-326
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('inspect an attempt, preserve the window in full screen and validate custom dates', async ({
  page,
}) => {
  await stubApi(page);
  await page.route('**/api/gantt?*', (route) => {
    const end = Date.parse(new URL(route.request().url()).searchParams.get('to')!);
    return route.fulfill({
      json: {
        now: new Date(),
        incomplete: true,
        attempts: [
          {
            jobId: 'i9',
            title: 'Build release',
            node: 'node-a',
            computer: 'Studio',
            status: 'Succeeded',
            start: new Date(end - 3600000),
            end: new Date(end - 1200000),
          },
        ],
      },
    });
  });
  await page.goto('/jobs');
  await page.getByRole('link', { name: 'Gantt' }).click({ timeout: 3000 });
  await page.getByText('7d', { exact: true }).click();
  await page.getByRole('button', { name: /^Build release/ }).click();
  const job = page.getByRole('link', { name: 'Open job' });
  await expect(job).toHaveAttribute('href', '/jobs/i9');
  const screen = page.getByRole('button', { name: 'Full screen', exact: true });
  await screen.click();
  await expect(screen).toHaveAttribute('aria-pressed', 'true');
  await page.evaluate(() => document.exitFullscreen());
  await expect(job).toBeVisible();
  await page.getByLabel('From', { exact: true }).fill('2025-02-02T10:00');
  await page.getByLabel('To', { exact: true }).fill('2025-02-01T10:00');
  await page.getByText('Apply', { exact: true }).click();
  await expect(page.getByText('End must follow start.')).toBeVisible();
  await page.getByLabel('From', { exact: true }).fill('2025-01-31T10:00');
  await page.getByText('Apply', { exact: true }).click();
  await expect(page.getByText('Studio')).toBeVisible();
  await page.setViewportSize({ width: 360, height: 780 });
  expect(await page.evaluate(() => document.body.scrollWidth)).toBeLessThanOrEqual(360);
});

test('a failed request can be retried, and an empty window can move and zoom', async ({ page }) => {
  await stubApi(page);
  const spans: number[] = [];
  await page.route('**/api/gantt?*', (route) => {
    const q = new URL(route.request().url()).searchParams;
    spans.push(Date.parse(q.get('to')!) - Date.parse(q.get('from')!));
    return spans.length === 1
      ? route.fulfill({ status: 503 })
      : route.fulfill({ json: { now: new Date(), incomplete: false, attempts: [] } });
  });
  await page.goto('/gantt');
  await page.getByRole('button', { name: 'Retry' }).click();
  await expect(page.getByText('No attempts in this window.')).toBeVisible();
  for (const name of ['Previous', 'Zoom in', 'Now']) {
    await page.getByRole('button', { name, exact: true }).click();
    await expect(page.getByText('No attempts in this window.')).toBeVisible();
  }
  expect(spans.map((ms) => ms / 3600000)).toEqual([24, 24, 24, 12, 12]);
});

test('forecast shows eligible slot lanes, evidence and blocked work', async ({ page }) => {
  await stubApi(page);
  await page.route('**/api/gantt?*', (route) =>
    route.fulfill({ json: { now: new Date(), attempts: [] } }),
  );
  await page.route('**/api/gantt/forecast?*', (route) => {
    const now = Date.now();
    return route.fulfill({
      json: {
        now: new Date(now),
        until: new Date(now + 86400000),
        summary: {
          slots: 2,
          occupied: 0,
          hours: 48,
          busy: 1,
          needed: 47,
          unavailable: 0,
          percent: 100 / 48,
          firstGap: new Date(now),
          computers: [],
        },
        computers: [{ id: 'A', name: 'Studio', slots: 2, reason: 'ready', free: 2 }],
        attempts: [
          {
            jobId: 'i9',
            node: 'A',
            computer: 'Studio',
            slot: 1,
            title: 'Release',
            status: 'Estimated',
            start: new Date(now),
            end: new Date(now + 3600000),
            estimate: { samples: 6, confidence: 'high', source: 'step' },
          },
        ],
        blocked: [{ jobId: 'i8', title: 'Review', reason: 'Workflow on hold' }],
        deferred: 0,
      },
    });
  });
  await page.goto('/gantt');
  await page.getByRole('button', { name: 'Forecast', exact: true }).click({ timeout: 3000 });
  await expect(page.getByText(/47 more needed/)).toBeVisible();
  await expect(page.getByRole('link', { name: 'Diagnostics' })).toHaveAttribute(
    'href',
    '/diagnostics',
  );
  await expect(page.getByText(/Workflow on hold/)).toBeVisible();
  await page.getByRole('button', { name: 'Release', exact: true }).click();
  await expect(page.getByText(/6 samples/)).toBeVisible();
  await expect(page.getByText('Slot 2', { exact: true })).toBeVisible();
});
