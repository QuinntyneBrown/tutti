// Traces to: L2-293. The Workflows page: tabs, tables, filters and what the address keeps.
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { WorkflowsPage } from './pages/workflows-page';

test.use({ timezoneId: 'America/Toronto', locale: 'en-US' });

// AC1, AC2, AC3, AC5
test('runs are a table with statuses in words, project names and relative days', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open('?tab=runs');
  await ui.expectNames([
    'Weekly price refresh', 'Staging release', 'Invoice export', 'Visual research', 'Gallery', 'Gallery', 'Goal', 'Coverage review',
  ]);
  await expect(ui.tab('Runs')).toHaveAccessibleName('Runs 8');
  await expect(ui.tab('Templates')).toHaveAccessibleName('Templates 2');
  await expect(ui.tab('Schedules')).toHaveAccessibleName('Schedules 2');
  const release = ui.row('Staging release');
  await expect(release).toContainText('Paused');
  await expect(release).toContainText('Invoice Studio');
  await expect(release).toContainText('Today, 7:10 AM');
  await expect(release.locator('time')).toHaveAttribute('title', /Sunday, December 27, 2026/);
  await expect(ui.row('Visual research')).toContainText('Yesterday, 9:40 PM');
  await expect(ui.row('Coverage review')).toContainText('Dec 22, 11:00 AM');
  await expect(page.getByText('newest 100 runs')).toBeVisible();
  await expect(release.getByRole('link')).toHaveAttribute('href', '/workflows/r2');
});

// AC1, AC4, AC5, AC6, AC9
test('search, project, status and sorting narrow the runs and stay in the address', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open('?tab=runs');
  await expect(ui.filter('Needs you')).toHaveAccessibleName('Needs you 2');
  await ui.filter('Needs you').click();
  await ui.expectNames(['Staging release', 'Visual research']);
  await ui.filter('Failed').click();
  await ui.expectNames(['Visual research', 'Gallery']);
  await page.getByRole('combobox', { name: 'Project' }).selectOption('Harbour');
  await ui.search.fill('gall harb');
  await expect(ui.filter('All')).toHaveAccessibleName('All 2');
  await ui.expectNames(['Gallery']);
  await expect(ui.search).toBeFocused();
  await expect(page).toHaveURL(/show=failed/);
  await page.reload();
  await ui.expectNames(['Gallery']);
  await expect(ui.search).toHaveValue('gall harb');
  await ui.row('Gallery').getByRole('link').click();
  await expect(page).toHaveURL(/\/workflows\/r6$/);
  await page.goBack();
  await ui.expectNames(['Gallery']);
  await ui.search.fill('payroll');
  await expect(page.getByText('No runs match')).toBeVisible();
  await page.getByRole('button', { name: 'Clear filters' }).click();
  await expect(ui.rows).toHaveCount(8);
  await expect(ui.search).toBeFocused();

  const jobs = page.getByRole('columnheader', { name: 'Jobs' });
  await jobs.getByRole('button').click();
  await expect(jobs).toHaveAttribute('aria-sort', 'descending');
  expect((await ui.names())[0]).toBe('Visual research');
  await jobs.getByRole('button').click();
  await expect(jobs).toHaveAttribute('aria-sort', 'ascending');
  expect((await ui.names()).at(-1)).toBe('Visual research');
});

// AC1, AC6
test('long lists have pages, tabs work from the keyboard and unknown values fall back', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  ui.runs = Array.from({ length: 32 }, (_, i) => ({
    id: 'n' + i, title: 'Nightly check ' + i, status: 'Succeeded', count: 1, createdAt: new Date(Date.UTC(2026, 11, 20, 12, -i)).toISOString(),
  }));
  await ui.open('?tab=runs&show=nonsense&page=99&sort=nope');
  await expect(page.getByText('31–32 of 32')).toBeVisible();
  await page.getByRole('button', { name: '1', exact: true }).click();
  await expect(page.getByText('1–15 of 32')).toBeVisible();
  await expect(ui.rows).toHaveCount(15);
  await ui.tab('Runs').press('ArrowRight');
  await expect(ui.tab('Templates')).toBeFocused();
  await expect(ui.tab('Templates')).toHaveAttribute('aria-selected', 'true');
  await expect(page).toHaveURL(/tab=templates/);
  await page.goBack();
  await expect(ui.tab('Runs')).toHaveAttribute('aria-selected', 'true');
});

// AC7
test('a template opens as a draft and its menu downloads or, after asking, deletes it', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open('?tab=templates');
  await expect(ui.row('Invoice export').getByRole('link')).toHaveAttribute('href', '/workflows/new?template=t1');
  await ui.menu('Invoice export', 'Delete');
  const dialog = page.getByRole('dialog', { name: 'Delete template?' });
  await expect(dialog).toContainText('Invoice export');
  await dialog.getByRole('button', { name: 'Cancel' }).click();
  await expect(page.getByRole('button', { name: 'More actions for Invoice export' })).toBeFocused();
  expect(ui.writes).toEqual([]);
  await ui.menu('Invoice export', 'Delete');
  await dialog.getByRole('button', { name: 'Delete template' }).click();
  await ui.expectNames(['Visual research']);
  expect(ui.writes).toEqual(['DELETE /workflows/templates/t1']);
  expect(await page.evaluate(() => document.activeElement !== document.body)).toBe(true);
});

// AC8
test('loops and scheduled workflows share one table and stop only after asking', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open('?tab=schedules');
  await ui.expectNames(['Weekly price refresh', 'Network check']);
  await expect(ui.row('Weekly price refresh')).toContainText('Hourly');
  await expect(ui.row('Network check')).toContainText('Every day');
  await expect(ui.row('Network check')).toContainText('Tomorrow, 1:00 AM');
  const stop = async (name: string) => {
    await ui.row(name).getByRole('button', { name: 'Stop' }).click();
    const dialog = page.getByRole('dialog', { name: 'Stop this schedule?' });
    await expect(dialog).toContainText('Existing work continues.');
    await dialog.getByRole('button', { name: 'Stop schedule' }).click();
    await expect(dialog).toHaveCount(0);
  };
  await stop('Network check');
  await ui.expectNames(['Weekly price refresh']);
  await stop('Weekly price refresh');
  await expect(page.getByText('Nothing is scheduled')).toBeVisible();
  expect(ui.writes).toEqual(['POST /workflows/loops/l1/stop', 'DELETE /schedules/s1']);
});

// AC9
test('one list that fails leaves the others usable, and active work refreshes in place', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  ui.broken.add('/workflows/templates');
  await ui.open('?tab=runs');
  await ui.search.fill('refresh');
  await ui.expectNames(['Weekly price refresh']);
  ui.runs = ui.runs.map((r) => (r['id'] === 'r1' ? { ...r, status: 'Succeeded', hasPendingWork: false } : r));
  await expect(ui.row('Weekly price refresh')).toContainText('Succeeded', { timeout: 6500 });
  await expect(ui.search).toBeFocused();
  await expect(ui.search).toHaveValue('refresh');
  await ui.tab('Templates').click();
  await expect(page.getByRole('alert')).toContainText('Couldn’t load templates');
  ui.broken.clear();
  await page.getByRole('button', { name: 'Try again' }).click();
  await ui.expectNames(['Invoice export', 'Visual research']);
  ui.broken.add('/schedules');
  await ui.open('?tab=schedules');
  await ui.expectNames(['Network check']);
  await expect(page.getByRole('alert')).toContainText('Couldn’t read all schedules');
});

for (const theme of ['light', 'dark'] as const) {
  // AC10
  test('every tab fits from 320 px and passes axe in ' + theme, async ({ page }) => {
    await page.emulateMedia({ colorScheme: theme });
    const ui = await new WorkflowsPage(page).setup();
    for (const tab of ['runs', 'templates', 'schedules', 'unattended']) {
      await ui.open('?tab=' + tab);
      await expect(ui.tab('Runs')).toHaveAccessibleName('Runs 8');
      for (const width of [320, 768, 1280]) {
        await page.setViewportSize({ width, height: 800 });
        expect(await page.evaluate(() => document.documentElement.scrollWidth), tab + ' at ' + width).toBeLessThanOrEqual(width);
        const { violations } = await new AxeBuilder({ page }).analyze();
        expect(violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual([]);
      }
    }
  });
}
