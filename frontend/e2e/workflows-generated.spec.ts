// L2-093 AC1, AC4, AC6. Exercise the workflow editor and decisions with an isolated owner API.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const generator = (page: Page) => page.getByRole('checkbox', { name: 'Create jobs from tasks' });
const mode = (page: Page) => page.getByRole('combobox', { name: 'Queue tasks' });
const prompt = (page: Page) => page.getByRole('textbox', { name: 'Prompt' });
const tasks = [
  { title: 'Verify totals', kind: 'test', prompt: 'Test line rounding and totals.' },
  { title: 'Verify refunds', kind: 'review', prompt: 'Review this input.\n' + 'x'.repeat(520) },
];

async function setup(page: Page, initial = 'Review') {
  await stubApi(page);
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', { value: undefined }),
  );
  let state = initial;
  let run = {
    id: 'run1',
    definition: {
      title: 'Invoices',
      cards: [
        {
          id: 1,
          title: 'Plan',
          prompt: 'Plan invoice changes',
          kind: 'spec',
          x: 40,
          y: 60,
          after: [],
          generation: 'review',
        },
      ],
    },
  };
  let fail = false;
  let offline = false;
  const decisions: string[] = [];
  await page.route('**/api/workflows**', async (route) => {
    if (/\/(artifacts|notices)$/.test(route.request().url())) return route.fulfill({ json: [] });
    const req = route.request();
    const path = new URL(req.url()).pathname;
    if (offline && req.method() === 'GET') return route.fulfill({ status: 503 });
    if (path.includes('/tasks/')) {
      expect(req.method()).toBe('POST');
      expect(req.postData()).toBeNull();
      decisions.push(path);
      if (fail) {
        fail = false;
        return route.fulfill({ status: 503 });
      }
      state = path.endsWith('/approve') ? 'Queued' : 'Dismissed';
      return route.fulfill({ status: 204 });
    }
    if (req.method() === 'POST') {
      run = req.postDataJSON();
      state = run.definition.cards[0].generation === 'review' ? 'Review' : 'Queued';
    }
    const queued = state === 'Queued';
    return route.fulfill({
      json: {
        ...run,
        status:
          state === 'Review'
            ? 'Needs review'
            : queued || state === 'Waiting'
              ? 'Queued'
              : 'Succeeded',
        count: run.definition.cards.length + (queued ? tasks.length : 0),
        jobs: run.definition.cards.map((card) => ({
          cardId: card.id,
          jobId: 'parent' + card.id,
          status: 'Succeeded',
        })),
        taskLists: [
          {
            cardId: 1,
            parentId: 'parent1',
            state,
            tasks: queued
              ? tasks.map((task, i) => ({
                  ...task,
                  jobId: 'child' + i,
                  status: i === 0 ? 'Succeeded' : 'Running',
                }))
              : state === 'Review'
                ? tasks
                : [],
          },
        ],
      },
    });
  });
  return {
    body: () => run,
    offline: (value: boolean) => (offline = value),
    decisions,
    fail: () => (fail = true),
    change: (next: string) => (state = next),
  };
}

test('generator is opt-in on jobs and loops and survives a copied draft without its results', async ({
  page,
}) => {
  const api = await setup(page);
  await page.goto('/workflows/new');
  await prompt(page).fill('Plan invoice changes');
  await expect(generator(page)).not.toBeChecked({ timeout: 2000 });
  await expect(mode(page)).toHaveCount(0);
  await generator(page).press('Space');
  await expect(mode(page)).toHaveValue('auto');
  await expect(mode(page).locator('option:checked')).toHaveText('Automatically · up to 20');
  await expect(page.locator('.workflow-card__face')).toContainText('· Tasks');
  await mode(page).selectOption('review');
  await button(page, 'Add loop').click();
  await expect(generator(page)).not.toBeChecked();
  await prompt(page).fill('Review invoices');
  await page.getByRole('textbox', { name: 'Interval' }).fill('one hour');
  await generator(page).check();
  await expect(mode(page)).toHaveValue('auto');
  await expect(page.getByText(/Every hour · Local fallback/)).toBeVisible();
  await expect(page.locator('.workflow-card__face').last()).toContainText('Loop 2 · Tasks', {
    timeout: 1000,
  });
  await generator(page).uncheck();
  await expect(mode(page)).toHaveCount(0);
  await expect(page.locator('.workflow-card__face').last()).toContainText('1 h');
  await button(page, 'Run workflow').click();
  await expect(button(page, 'Review tasks')).toBeVisible();
  await button(page, 'Review tasks').click();
  await expect(page.getByText('Workflow started', { exact: true })).toHaveCount(0, {
    timeout: 1000,
  });
  expect(api.body().definition.cards[0].generation).toBe('review');
  expect(api.body().definition.cards[1].generation).toBeUndefined();
  await button(page, 'Use as draft').click();
  await expect(mode(page)).toHaveValue('review');
  await expect(page.getByText('Verify totals')).toHaveCount(0);
  await mode(page).selectOption('auto');
  await button(page, 'Run workflow').click();
  await expect(page.getByRole('link', { name: /Verify totals/ })).toBeVisible();
  expect(api.body().definition.cards[0].generation).toBe('auto');
  expect(api.body()).not.toHaveProperty('taskLists');
});

test('generator reviews the full list, retains it on failure and links to each approved job', async ({
  page,
}) => {
  const api = await setup(page);
  await page.goto('/workflows/run1');
  await button(page, 'Review tasks').press('Enter', { timeout: 2200 });
  await expect(page.getByRole('heading', { name: 'Tasks from Job 1' })).toBeFocused();
  await expect(page.getByText(tasks[0].prompt)).toBeVisible();
  await expect(page.getByText(tasks[1].prompt)).toBeVisible();
  const kind = page.getByText('test', { exact: true });
  await expect(kind).toBeVisible();
  const label = (await page.getByText('Verify totals', { exact: true }).boundingBox())!;
  expect((await kind.boundingBox())!.x).toBeGreaterThan(label.x + label.width + 2);
  api.fail();
  await button(page, 'Queue 2 jobs').press('Enter');
  await expect(page.getByRole('alert')).toContainText('Couldn’t queue the jobs.');
  await expect(page.getByText(tasks[0].prompt)).toBeVisible();
  await button(page, 'Queue 2 jobs').click();
  await expect(button(page, 'Review tasks')).toHaveCount(0);
  await expect(page.getByText('3 jobs', { exact: true })).toBeVisible();
  await expect(page.getByRole('link', { name: /Verify totals.*Succeeded/ })).toHaveAttribute(
    'href',
    '/jobs/child0',
  );
  await expect(page.getByRole('link', { name: /Verify refunds.*Running/ })).toHaveAttribute(
    'href',
    '/jobs/child1',
  );
  expect(api.decisions).toEqual(Array(2).fill('/api/workflows/run1/tasks/1/approve'));
});

for (const colorScheme of ['light', 'dark'] as const) {
  test(
    'generator review fits a phone and can be dismissed by touch in ' + colorScheme,
    async ({ browser }) => {
      const context = await browser.newContext({
        colorScheme,
        hasTouch: true,
        viewport: { width: 320, height: 780 },
      });
      try {
        const page = await context.newPage();
        const api = await setup(page);
        await page.goto('/workflows/run1');
        await button(page, 'Review tasks').tap({ timeout: 2200 });
        expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
          320,
        );
        const axe = await new AxeBuilder({ page }).analyze();
        expect(
          axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious'),
        ).toEqual([]);
        await button(page, 'Dismiss').tap();
        await expect(page.getByText('Tasks dismissed.')).toBeVisible();
        await expect(button(page, 'Queue 2 jobs')).toHaveCount(0);
        expect(api.decisions).toEqual(['/api/workflows/run1/tasks/1/dismiss']);
      } finally {
        await context.close();
      }
    },
  );
}

test('generator watches for completed output and distinguishes empty and failed lists', async ({
  page,
}) => {
  const api = await setup(page, 'Waiting');
  await page.goto('/workflows/run1');
  await expect(page.getByText('Waiting for the task list…')).toBeVisible({ timeout: 2000 });
  api.change('Empty');
  await expect(page.getByText('No tasks returned.')).toBeVisible();
  api.change('Failed');
  await page.reload();
  await expect(page.getByText(/Task generation failed/)).toBeVisible();
  await expect(button(page, 'Review tasks')).toHaveCount(0);
  expect(api.decisions).toEqual([]);
});

test('generator keeps the list visible across a transient refresh failure', async ({ page }) => {
  const api = await setup(page);
  await page.goto('/workflows/run1');
  await expect(button(page, 'Review tasks')).toBeVisible();
  api.offline(true);
  await expect(page.getByRole('alert')).toContainText('Couldn’t refresh the run.');
  await expect(page.getByText(tasks[0].prompt)).toBeVisible();
  api.offline(false);
  api.change('Dismissed');
  await expect(page.getByText('Tasks dismissed.')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});
