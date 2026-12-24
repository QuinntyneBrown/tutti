// Acceptance Test
// Traces to: L2-262 (AC1-AC5), L2-036, L2-055, L2-056, L2-109
import { expect, test } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { stubApi } from './stub-api';
import { PEER_ID, SELF_ID, at, job, peer } from '../projects/tutti/src/app/testing/fixtures';

const LONG_PEER_ID = '33333333-3333-4333-8333-333333333333';
const LONG_PEER_NAME = 'Engineering Workstation With An Extraordinarily Long Hostname 01';

test.describe('Job board Failed tab, Computer filter and Computers panel cleanup (L2-262)', () => {
  // AC1, AC2, AC3, AC4
  test('filters by Failed and Computer, preserves filters across job detail, and removes Troubleshoot from Computers', async ({
    page,
  }) => {
    await page.setViewportSize({ width: 1280, height: 900 });
    await stubApi(page);
    await page.goto('/jobs');
    await expect(page.locator('.job-list__row').first()).toBeVisible();

    // AC4: No Troubleshoot link in the Computers panel on /jobs.
    const computersPanel = page.locator('app-computers-panel');
    await expect(computersPanel.locator('a[href="/diagnostics"]')).toHaveCount(0);
    await expect(computersPanel.getByRole('link', { name: /Troubleshoot/i })).toHaveCount(0);

    // AC1: Failed tab is present with count and filters directly to Failed jobs.
    const failedTab = page.getByRole('tab', { name: /^Failed \d+$/ });
    await expect(failedTab).toBeVisible();
    await failedTab.click();
    await expect(page).toHaveURL(/\/jobs\?status=failed$/);
    await expect(failedTab).toHaveAttribute('aria-selected', 'true');
    const failedStatuses = await page
      .locator('.job-list__row .status-track')
      .evaluateAll((els) => els.map((e) => e.getAttribute('aria-label')));
    expect(failedStatuses.length).toBeGreaterThan(0);
    expect(failedStatuses.every((s) => s === 'Status: Failed')).toBe(true);

    // AC2: Computer filter lists all computers plus known computers, filters the list, and survives job detail navigation.
    const computerSelect = page.getByRole('combobox', { name: 'Computer', exact: true });
    await expect(computerSelect).toBeVisible();
    await computerSelect.selectOption(PEER_ID);
    await expect(page).toHaveURL(new RegExp(`/jobs\\?status=failed&node=${PEER_ID}$`));
    await expect(page.locator('.job-list__row').first()).toBeVisible();

    await page.locator('.job-list__row').first().click();
    await expect(page).toHaveURL(new RegExp(`/jobs/[^/?]+\\?status=failed&node=${PEER_ID}$`));
    // Job detail still links to /diagnostics (AC4).
    await expect(page.locator('a[href^="/diagnostics"]')).toBeVisible();
    await page.locator('a.page-layout__back').click();
    await expect(page).toHaveURL(new RegExp(`/jobs\\?status=failed&node=${PEER_ID}$`));
    await expect(failedTab).toHaveAttribute('aria-selected', 'true');
    await expect(computerSelect).toHaveValue(PEER_ID);

    // AC3: Combined filter matching nothing shows plain-language empty text and Clear filters resets everything.
    await computerSelect.selectOption(SELF_ID);
    await expect(page.locator('.empty__title')).toHaveText('No jobs match');
    await expect(page.locator('.empty__text')).toHaveText("Nothing failed on Ada's MacBook Pro right now.");
    await page.getByRole('button', { name: 'Clear filters' }).click();
    await expect(page).toHaveURL(/\/jobs$/);
    await expect(computerSelect).toHaveValue('all');
    await expect(page.getByRole('tab', { name: 'All', exact: true })).toHaveAttribute('aria-selected', 'true');
  });

  // AC1 & AC2: Older failed jobs past the 50 newest done jobs and node-scoped server query.
  test('loads older failed jobs and node-scoped server history when more than 50 done jobs exist', async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 900 });
    await stubApi(page);
    const oldFailedOnPeer = job({
      jobId: 'old-fail-peer',
      title: 'Older failure on Kofi ThinkPad',
      status: 'Failed',
      node: PEER_ID,
      reason: 'exit code 1',
      createdAt: at(9, 0),
      completedAt: at(9, 5),
    });
    const newerSucceeded = Array.from({ length: 50 }, (_, i) =>
      job({
        jobId: `ok-${i}`,
        title: `Recent success ${i}`,
        status: 'Succeeded',
        node: SELF_ID,
        createdAt: at(12, 0),
        completedAt: at(13, 59 - i),
      }),
    );
    const requestedUrls: string[] = [];
    await page.route('**/api/jobs**', async (route) => {
      const url = new URL(route.request().url());
      requestedUrls.push(url.search);
      const status = url.searchParams.get('status');
      const node = url.searchParams.get('node');
      if (status === 'active') return route.fulfill({ json: { items: [], total: 0, nextCursor: null } });
      if (status === 'failed' && node === PEER_ID)
        return route.fulfill({ json: { items: [oldFailedOnPeer], total: 1, nextCursor: null } });
      if (status === 'done' && node === PEER_ID)
        return route.fulfill({ json: { items: [oldFailedOnPeer], total: 1, nextCursor: null } });
      if (status === 'failed')
        return route.fulfill({ json: { items: [oldFailedOnPeer], total: 1, nextCursor: null } });
      if (status === 'done')
        return route.fulfill({ json: { items: newerSucceeded, total: 80, nextCursor: 'done-next' } });
      return route.fulfill({ json: { items: [], total: 0, nextCursor: null } });
    });

    await page.goto('/jobs');
    await expect(page.getByRole('tab', { name: 'Failed 1' })).toBeVisible();
    await page.getByRole('combobox', { name: 'Computer', exact: true }).selectOption(PEER_ID);
    await expect(page.getByText('Older failure on Kofi ThinkPad')).toBeVisible();
    expect(requestedUrls.some((s) => s.includes(`node=${PEER_ID}`))).toBe(true);
  });

  // AC5: Responsive (320px phone & 1280px desktop), light & dark themes, keyboard, long computer name truncation, axe WCAG 2.2 AA.
  for (const scheme of ['dark', 'light'] as const) {
    for (const width of [320, 1280] as const) {
      test(`Failed tab and Computer filter stay accessible and overflow-free at ${width} px (${scheme})`, async ({
        page,
      }) => {
        await page.emulateMedia({ colorScheme: scheme });
        await page.setViewportSize({ width, height: 850 });
        await stubApi(page);
        await page.route('**/api/peers', (r) =>
          r.fulfill({
            json: [peer({ cpu: 86, latencyMs: 3 }), peer({ nodeId: LONG_PEER_ID, name: LONG_PEER_NAME })],
          }),
        );
        await page.goto('/jobs');
        await expect(page.locator('.job-list__row').first()).toBeVisible();

        const computerSelect = page.getByRole('combobox', { name: 'Computer', exact: true });
        await computerSelect.selectOption(LONG_PEER_ID);
        await expect(page.locator('.empty__title')).toHaveText('No jobs match');
        await page.getByRole('tab', { name: /^Failed \d+$/ }).focus();
        await page.keyboard.press('Enter');
        await expect.poll(() => new URL(page.url()).searchParams.get('status')).toBe('failed');
        await expect.poll(() => new URL(page.url()).searchParams.get('node')).toBe(LONG_PEER_ID);

        const overflow = await page.evaluate(
          () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
        );
        expect(overflow).toBeLessThanOrEqual(1);

        const selectWidth = (await computerSelect.boundingBox())!.width;
        expect(selectWidth).toBeLessThanOrEqual(width);

        const results = await new AxeBuilder({ page })
          .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
          .analyze();
        expect(
          results.violations
            .filter((v) => v.impact === 'serious' || v.impact === 'critical')
            .map((v) => v.id),
        ).toEqual([]);
      });
    }
  }
});
