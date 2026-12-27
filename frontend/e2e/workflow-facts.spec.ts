// Traces to: L2-294. What the Workflows page says about each run besides its status.
import { expect, test } from '@playwright/test';
import { WorkflowsPage } from './pages/workflows-page';

test.use({ timezoneId: 'America/Toronto', locale: 'en-US' });

// AC1, AC2, AC3
test('a run says how far it is, how long it took and why it waits or failed', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open('?tab=runs');
  await expect(ui.row('Weekly price refresh')).toContainText('1 of 3 jobs');
  await expect(ui.row('Weekly price refresh')).toContainText('24 min');
  await expect(ui.row('Staging release')).toContainText('5 of 8 jobs');
  await expect(ui.row('Staging release')).toContainText('2 h 20 min');
  await expect(ui.row('Staging release')).toContainText('Waiting at “Approve the configuration”');
  await expect(ui.row('Invoice export')).toContainText('3 jobs');
  await expect(ui.row('Invoice export')).not.toContainText(' of ');
  await expect(ui.row('Visual research')).toContainText('Failed at “Collect references” · Timed out');
  await expect(ui.row('Gallery').first()).toContainText('42 s');
  await expect(ui.row('Gallery').last()).toContainText('Failed at “Sort the pictures”');
  await expect(ui.row('Gallery').last()).not.toContainText('Unknown');
  await expect(ui.row('Goal')).toContainText('3 d 4 h');
  await expect(ui.row('Coverage review')).toContainText('—');

  await page.getByRole('button', { name: 'Duration' }).click();
  await ui.expectNames([
    'Goal', 'Visual research', 'Staging release', 'Gallery', 'Weekly price refresh', 'Invoice export', 'Gallery', 'Coverage review',
  ]);
  await expect(page).toHaveURL(/sort=time/);
});

// AC5
test('a template shows its latest run and sorts by it', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  ui.templates.push({ id: 't3', title: 'After-hours study', count: 4, revision: 1 });
  await ui.open('?tab=templates');
  await expect(ui.row('Invoice export')).toContainText('Succeeded');
  await expect(ui.row('Invoice export')).toContainText('Today, 6:00 AM');
  await expect(ui.row('After-hours study')).toContainText('Never run');
  await page.getByRole('button', { name: 'Last run' }).click();
  await ui.expectNames(['Invoice export', 'Visual research', 'After-hours study']);
});

// AC5: two workflows can share a title, and one workflow can be renamed.
test('a failure is settled by a newer run of the same template', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  ui.runs = [
    { ...ui.runs[3], id: 'r9', title: 'Harbour · Visual study', status: 'Succeeded', createdAt: '2026-12-27T09:00:00Z' },
    ...ui.runs,
  ];
  await ui.open('?tab=runs&show=needs');
  await ui.expectNames(['Staging release']);
});

// AC4
test('a run from a template, or from a copy of its run, says which template it was', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  const definition = {
    title: 'Invoice export',
    cards: [{ id: 1, title: 'Totals', kind: 'review', prompt: 'Check the totals.', x: 24, y: 44, after: [] }],
  };
  const sent: Record<string, unknown>[] = [];
  await page.route('**/api/workflows/templates/t1', (route) => route.fulfill({ json: { id: 't1', revision: 4, definition } }));
  await page.route('**/api/workflows/r3', (route) => route.fulfill({ json: { ...ui.runs[2], definition, jobs: [] } }));
  await page.route('**/api/workflows', (route) => {
    if (route.request().method() === 'GET') return route.fulfill({ json: ui.runs });
    sent.push(route.request().postDataJSON());
    return route.fulfill({ status: 500, json: { title: 'Not now' } });
  });
  for (const query of ['template=t1', 'from=r3']) {
    await page.goto('/workflows/new?' + query);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await page.getByRole('button', { name: 'Run workflow' }).click();
    await expect(page.getByText('Not now')).toBeVisible();
  }
  expect(sent.map((body) => body['templateId'])).toEqual(['t1', 't1']);
});
