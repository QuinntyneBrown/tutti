// Traces to L2-336 AC1–4
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

for (const path of ['/report-cards', '/tablet/report-cards']) {
  test('control a job and request an update before replay from ' + path, async ({ page }) => {
    await stubApi(page);
    await page.setViewportSize({ width: 768, height: 1024 });
    let cancelled = false,
      restarted = false;
    let request: { message: string; tutti: boolean } | undefined;
    await page.route('**/api/workflows/report-cards?controls=true', (route) =>
      route.fulfill({
        json: [
          {
            runId: 'r1',
            title: 'Build',
            grade: 'A',
            status: 'Running',
            active: true,
            updated: new Date(),
            completed: 0,
            remaining: 1,
            cancelled: 0,
            machines: [],
            failures: [],
            controls: {
              jobs: [
                {
                  id: 'j1',
                  title: 'Test',
                  status: cancelled ? 'Cancelled' : 'Running',
                  canCancel: !cancelled,
                  canRestart: cancelled,
                },
              ],
              restart: request ? { state: 'Waiting', baseline: '1.2.3', requestId: 'k1' } : null,
            },
          },
        ],
      }),
    );
    await page.route('**/api/jobs/j1/cancel', (route) => {
      cancelled = true;
      return route.fulfill({ json: {} });
    });
    await page.route('**/api/workflows/r1/resume', (route) => {
      restarted = route.request().postDataJSON().steps[0].jobId === 'j1';
      return route.fulfill({ json: {} });
    });
    await page.route('**/api/workflows/r1/restart', (route) => {
      request = route.request().postDataJSON();
      return route.fulfill({ status: 202, json: {} });
    });
    await page.goto(path);
    await page.getByRole('link', { name: /Build/ }).click({ timeout: 3000 });
    const button = (name: string) => page.getByRole('button', { name, exact: true });
    await button('Cancel job').click({ timeout: 4000 });
    await button('Restart job').click();
    await expect.poll(() => restarted).toBeTruthy();
    await button('Restart').click();
    const message = 'Create issues and implement fixes for A B C in tutti';
    await page.getByLabel(/Message for the starting computer/).fill(message);
    await expect(page.getByRole('checkbox', { name: /Fix Tutti/ })).toBeChecked();
    await button('Confirm restart').click();
    await expect(page.getByText(/Waiting for Tutti newer than 1.2.3/)).toBeVisible();
    expect(request).toMatchObject({ message, tutti: true });
    expect(
      await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth),
    ).toBeTruthy();
  });
}
