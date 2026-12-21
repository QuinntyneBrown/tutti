// Traces to: L2-100. Exercise owner controls with a deterministic local time zone.
import { test, expect, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { stubApi } from './stub-api';

test.use({ timezoneId: 'America/Toronto' });
const button = (p: Page, name: string) => p.getByRole('button', { name, exact: true });
async function setup(page: Page) {
  await stubApi(page);
  const posts: Record<string, unknown>[] = [];
  const deletes: string[] = [];
  await page.route('**/api/workflows**', (r) => r.fulfill({ json: [] }));
  await page.route('**/api/schedules**', async (r) => {
    const req = r.request();
    if (req.method() === 'DELETE') {
      deletes.push(req.url());
      return r.fulfill({ status: deletes.length === 1 ? 503 : 204 });
    }
    if (req.method() === 'POST') {
      posts.push(req.postDataJSON());
      return r.fulfill({ status: 201, json: { id: 'new' } });
    }
    return r.fulfill({
      json: [
        {
          id: 'monthly',
          title: 'Invoice export',
          kind: 'workflow',
          nextAt: '2040-03-05T14:00:00Z',
          weeklyZone: 'America/Toronto',
          lastId: 'previous',
        },
      ],
    });
  });
  return { posts, deletes };
}
async function timing(page: Page, repeat: string) {
  const toggle = page.getByRole('switch', { name: 'Schedule for later' });
  await expect(toggle).toBeVisible({ timeout: 3000 });
  await toggle.click();
  await page.getByLabel('Start date').fill('2040-03-05');
  await page.getByLabel('Start time').fill('09:00');
  await page.getByRole('combobox', { name: 'Repeat', exact: true }).selectOption({ label: repeat });
}
test('one-time job rejects a past date, keeps edits and schedules Christmas once', async ({
  page,
}) => {
  const { posts } = await setup(page);
  await page.goto('/jobs');
  await button(page, 'New job').click();
  await page.getByRole('textbox', { name: 'Prompt' }).fill('Review the report');
  await timing(page, 'Once');
  await page.getByLabel('Start date').fill('2000-12-25');
  await button(page, 'Schedule job').click();
  await expect(page.getByRole('alert')).toContainText('future');
  expect(posts).toHaveLength(0);
  await page.getByLabel('Start date').fill('2040-12-25');
  await button(page, 'Schedule job').click();
  await expect(page.getByText('Job scheduled', { exact: true })).toBeVisible();
  expect(posts).toEqual([
    {
      startAt: '2040-12-25T14:00:00.000Z',
      job: expect.objectContaining({ prompt: 'Review the report' }),
    },
  ]);
});
test('hourly job retains its prompt and time on a rejected save', async ({ page }) => {
  const { posts } = await setup(page);
  await page.route(
    '**/api/schedules',
    (r) => r.fulfill({ status: 400, json: { title: 'Check the repository.' } }),
    { times: 1 },
  );
  await page.goto('/jobs');
  await button(page, 'New job').click();
  await page.getByRole('textbox', { name: 'Prompt' }).fill('Review open issues');
  await timing(page, 'Hourly');
  await button(page, 'Schedule job').click();
  await expect(page.getByRole('alert')).toContainText('Check the repository.');
  await button(page, 'Schedule job').click();
  await expect.poll(() => posts.length).toBe(1);
  expect(posts[0]).toMatchObject({
    everySeconds: 3600,
    startAt: '2040-03-05T14:00:00.000Z',
    job: { prompt: 'Review open issues' },
  });
});
test('weekly workflow reviews parameter values before scheduling on Monday', async ({ page }) => {
  const { posts } = await setup(page);
  await page.goto('/workflows/new');
  await page.getByRole('textbox', { name: 'Prompt', exact: true }).fill('Review {{topic}}');
  await page.locator('summary').filter({ hasText: 'Workflow parameters' }).click();
  await button(page, 'Add parameter').first().click();
  await page.getByRole('textbox', { name: 'Name', exact: true }).first().fill('topic');
  await timing(page, 'Weekly');
  await expect(page.getByText(/Weekly on Monday/)).toBeVisible();
  await button(page, 'Schedule workflow').click();
  const dialog = page.getByRole('dialog', { name: 'Schedule workflow' });
  await dialog.getByRole('textbox', { name: 'topic' }).fill('Invoices');
  expect(posts).toHaveLength(0);
  await dialog.getByRole('button', { name: 'Schedule workflow' }).click();
  await expect(page).toHaveURL(/\/workflows$/);
  expect(posts).toEqual([
    {
      weeklyZone: 'America/Toronto',
      startAt: '2040-03-05T14:00:00.000Z',
      definition: expect.objectContaining({
        cards: [expect.objectContaining({ prompt: 'Review {{topic}}' })],
      }),
      values: [{ name: 'topic', value: 'Invoices' }],
    },
  ]);
});
for (const [route, width] of [
  ['jobs', 320],
  ['workflows', 1280],
] as const) {
  test('manage schedules from ' + route, async ({ page }) => {
    await page.setViewportSize({ width, height: 760 });
    const { deletes } = await setup(page);
    await page.goto('/' + route);
    const open = button(page, 'Schedules');
    await expect(open).toBeVisible({ timeout: 3000 });
    await open.click();
    await expect(page.getByRole('link', { name: 'View latest run' })).toHaveAttribute(
      'href',
      '/workflows/previous',
    );
    await button(page, 'Stop').click();
    await expect(page.getByText(/Existing work will continue/)).toBeVisible();
    expect(deletes).toHaveLength(0);
    expect(
      await page.locator('[role=dialog]').evaluate((el) => el.scrollWidth <= el.clientWidth),
    ).toBe(true);
    const audit = await new AxeBuilder({ page }).include('[role=dialog]').analyze();
    expect(
      audit.violations.filter((v) => ['serious', 'critical'].includes(v.impact ?? '')),
    ).toEqual([]);
    await button(page, 'Stop schedule').click();
    await expect(page.getByRole('alert')).toContainText('Couldn’t stop');
    await button(page, 'Stop schedule').click();
    await expect(page.getByText(/No upcoming schedules/)).toBeVisible();
    expect(deletes[1]).toMatch(/\/api\/schedules\/monthly$/);
    await page.keyboard.press('Escape');
    await expect(open).toBeFocused();
  });
}

test('phone rejects missing daylight-saving time and keeps the draft', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 740 });
  const { posts } = await setup(page);
  await page.goto('/jobs');
  await button(page, 'New job').click();
  await page.getByRole('textbox', { name: 'Prompt' }).fill('Check the build');
  await timing(page, 'Weekly');
  await page.getByLabel('Start date').fill('2040-03-11');
  await page.getByLabel('Start time').fill('02:30');
  await button(page, 'Schedule job').click();
  await expect(page.getByRole('alert')).toContainText('time zone');
  await expect(page.getByLabel('Start time')).toHaveValue('02:30');
  expect(posts).toHaveLength(0);
  const audit = await new AxeBuilder({ page }).include('[role=dialog]').analyze();
  expect(audit.violations.filter((v) => ['serious', 'critical'].includes(v.impact ?? ''))).toEqual(
    [],
  );
  expect(
    await page.locator('.dialog__body').evaluate((el) => el.scrollWidth <= el.clientWidth),
  ).toBe(true);
});
test('a loop cannot be nested in a schedule', async ({ page }) => {
  const { posts } = await setup(page);
  await page.goto('/workflows/new');
  await timing(page, 'Hourly');
  await button(page, 'Add loop').click();
  await button(page, 'Schedule workflow').click();
  await expect(page.getByRole('alert')).toContainText('Remove the loop');
  expect(posts).toHaveLength(0);
});
test('retry loads schedules and keeping a schedule sends no deletion', async ({ page }) => {
  const { deletes } = await setup(page);
  await page.route('**/api/schedules', (r) => r.fulfill({ status: 503 }), { times: 1 });
  await page.goto('/jobs');
  await button(page, 'Schedules').click();
  await button(page, 'Try again').click();
  await button(page, 'Stop').click();
  await expect(button(page, 'Keep schedule')).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(button(page, 'Stop')).toBeFocused();
  expect(deletes).toHaveLength(0);
  await button(page, 'Refresh').click();
  await expect(page.getByText(/Weekly on Monday/)).toBeVisible();
});
