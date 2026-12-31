// Acceptance Test
// Traces to: L2-262 (AC1-AC5), L2-264 (AC1, AC2, AC4, AC5), L2-036, L2-055, L2-056, L2-109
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

    const computerSelect = page.getByRole('combobox', { name: 'Computer', exact: true });
    await expect(computerSelect).toHaveValue(SELF_ID);
    await computerSelect.selectOption('all');
    await expect(page).toHaveURL(/\/jobs\?node=all$/);
    await page.reload();
    await expect(computerSelect).toHaveValue('all');

    // AC4: No Troubleshoot link in the Computers panel on /jobs.
    const computersPanel = page.locator('app-computers-panel');
    await expect(computersPanel.locator('a[href="/diagnostics"]')).toHaveCount(0);
    await expect(computersPanel.getByRole('link', { name: /Troubleshoot/i })).toHaveCount(0);

    // AC1: Failed tab is present with count and filters directly to Failed jobs.
    const failedTab = page.getByRole('tab', { name: /^Failed \d+$/ });
    await expect(failedTab).toBeVisible();
    await failedTab.click();
    await expect(page).toHaveURL(/\/jobs\?node=all&status=failed$/);
    await expect(failedTab).toHaveAttribute('aria-selected', 'true');
    const failedStatuses = await page
      .locator('.job-list__row .status-track')
      .evaluateAll((els) => els.map((e) => e.getAttribute('aria-label')));
    expect(failedStatuses.length).toBeGreaterThan(0);
    expect(failedStatuses.every((s) => s === 'Status: Failed')).toBe(true);

    // AC2: Computer filter lists all computers plus known computers, filters the list, and survives job detail navigation.
    await expect(computerSelect).toBeVisible();
    await computerSelect.selectOption(PEER_ID);
    await expect(page).toHaveURL(new RegExp(`/jobs\\?node=${PEER_ID}&status=failed$`));
    await expect(page.locator('.job-list__row').first()).toBeVisible();

    await page.locator('.job-list__row').first().click();
    await expect(page).toHaveURL(new RegExp(`/jobs/[^/?]+\\?node=${PEER_ID}&status=failed$`));
    // Job detail still links to /diagnostics (AC4).
    await expect(page.locator('a[href^="/diagnostics"]')).toBeVisible();
    await page.locator('a.page-layout__back').click();
    await expect(page).toHaveURL(new RegExp(`/jobs\\?node=${PEER_ID}&status=failed$`));
    await expect(failedTab).toHaveAttribute('aria-selected', 'true');
    await expect(computerSelect).toHaveValue(PEER_ID);

    // AC3: Combined filter matching nothing shows plain-language empty text and Clear filters resets everything.
    await computerSelect.selectOption(SELF_ID);
    await expect(page.locator('.empty__title')).toHaveText('No jobs match');
    await expect(page.locator('.empty__text')).toHaveText("Nothing failed on Ada's MacBook Pro right now.");
    await page.getByRole('button', { name: 'Clear filters' }).click();
    await expect(page).toHaveURL(/\/jobs\?node=all$/);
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
    await expect(page.getByRole('tab', { name: 'Past errors 1' })).toBeVisible();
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

test.describe('Failed within and the computer groups (L2-264)', () => {
  const minutesAgo = (m: number) => new Date(Date.now() - m * 60_000).toISOString();
  const failed = (jobId: string, title: string, minutes: number, over: object = {}) =>
    job({ jobId, title, status: 'Failed', node: SELF_ID, createdAt: minutesAgo(minutes + 60), completedAt: minutesAgo(minutes), ...over });
  const jobs = () => [
    failed('w1', 'Here ten minutes ago', 10),
    failed('w2', 'There twenty minutes ago', 20, { node: PEER_ID }),
    failed('w3', 'Private two hours ago', 120, { localOnly: true }),
    failed('w4', 'There last month', 43_200, { node: PEER_ID }),
  ];

  // AC1, AC2, AC4
  test('narrows failures by window and computer group, keeps them across job detail, and clears them', async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 900 });
    await stubApi(page, { jobs: jobs() });
    await page.goto('/jobs?status=failed&node=all');
    const titles = page.locator('.job-list__title');
    await expect(titles).toHaveCount(4);
    const within = page.getByRole('combobox', { name: 'Failed within', exact: true });
    const computer = page.getByRole('combobox', { name: 'Computer', exact: true });

    await within.selectOption({ label: 'last 30 min' });
    await expect(titles).toHaveText(['Here ten minutes ago', 'There twenty minutes ago']);
    await computer.selectOption({ label: 'other computers' });
    await expect(titles).toHaveText(['There twenty minutes ago']);
    await expect(page).toHaveURL(/\/jobs\?status=failed&node=others&within=30$/);

    await page.locator('.job-list__row').first().click();
    await expect(page).toHaveURL(/\/jobs\/w2\?status=failed&node=others&within=30$/);
    await page.locator('a.page-layout__back').click();
    await expect(within).toHaveValue('30');
    await expect(computer).toHaveValue('others');
    await expect(titles).toHaveText(['There twenty minutes ago']);

    await within.selectOption({ label: 'last 15 min' });
    await expect(page.locator('.empty__text')).toHaveText('Nothing failed on other computers in the last 15 min.');
    await computer.selectOption({ label: 'this computer only jobs' });
    await within.selectOption({ label: 'last 6 hours' });
    await expect(titles).toHaveText(['Private two hours ago']);

    await within.selectOption({ label: 'last 15 min' });
    await page.getByRole('button', { name: 'Clear filters' }).click();
    await expect(page).toHaveURL(/\/jobs\?node=all$/);
    await expect(within).toHaveCount(0);
  });

  // AC5
  for (const scheme of ['dark', 'light'] as const) {
    for (const width of [320, 1280] as const) {
      test(`the filters fit and stay accessible at ${width} px (${scheme})`, async ({ page }, info) => {
        await page.emulateMedia({ colorScheme: scheme });
        await page.setViewportSize({ width, height: 850 });
        const client = { id: '0f8c1c1e-0000-4000-8000-000000000002', name: 'Release bot', kind: 'cli' as const };
        await stubApi(page, { jobs: [...jobs(), failed('w5', 'From a client', 5, { client })] });
        await page.goto('/jobs?status=failed&node=local-only&within=360');
        await expect(page.locator('.job-list__title')).toHaveText(['Private two hours ago']);

        const within = page.getByRole('combobox', { name: 'Failed within', exact: true });
        await page.getByRole('combobox', { name: 'Computer', exact: true }).focus();
        await page.keyboard.press('Tab');
        await expect(within).toBeFocused();

        const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
        expect(overflow).toBeLessThanOrEqual(1);
        const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze();
        expect(results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical').map((v) => v.id)).toEqual([]);
        await page.locator('section', { has: page.locator('#jobs-title') }).screenshot({ path: info.outputPath('filters.png') });
      });
    }
  }
});
