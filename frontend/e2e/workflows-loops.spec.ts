// L2-092. Editor and controls with isolated time, owner API and on-device model.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const input = (page: Page, name: string) => page.getByRole('textbox', { name, exact: true });

async function setup(page: Page, model = false) {
  await stubApi(page);
  await page.addInitScript((available) => {
    Object.defineProperty(window, 'LanguageModel', {
      value: available
        ? {
            availability: async () => 'available',
            create: async () => ({
              prompt: async (
                text: string,
                options: { responseConstraint: { properties: Record<string, unknown> } },
              ) => {
                if ('seconds' in options.responseConstraint.properties) {
                  if (text.includes('slow')) {
                    await new Promise((resolve) => setTimeout(resolve, 1250));
                    return JSON.stringify({ seconds: 3600 });
                  }
                  return JSON.stringify({ seconds: 1800 });
                }
                return JSON.stringify({
                  title: 'Check invoices',
                  jobs: [
                    { title: 'Build export', kind: 'implement' },
                    { title: 'Test totals', kind: 'test' },
                  ],
                });
              },
              destroy() {},
            }),
          }
        : undefined,
    });
  }, model);
  let stopped = false;
  let submitted:
    | {
        id: string;
        definition: {
          title: string;
          cards: { id: number; loop?: { interval: string; seconds: number; scope: string } }[];
        };
      }
    | undefined;
  const schedule = () => ({
    id: submitted?.id,
    title: submitted?.definition.title,
    seconds: 1800,
    nextAt: '2026-12-21T13:30:00Z',
    lastRunId: submitted?.id,
    stopped,
  });
  await page.route('**/api/schedules', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/workflows**', (route) => {
    if (route.request().url().endsWith('/artifacts')) return route.fulfill({ json: [] });
    const req = route.request();
    const path = new URL(req.url()).pathname;
    if (path.endsWith('/stop')) {
      expect(path).toBe('/api/workflows/loops/' + submitted!.id + '/stop');
      expect(req.method()).toBe('POST');
      stopped = true;
      return route.fulfill({ status: 204 });
    }
    if (path.endsWith('/loops'))
      return route.fulfill({ json: submitted && !stopped ? [schedule()] : [] });
    if (path.endsWith('/templates')) return route.fulfill({ json: [] });
    if (path.endsWith('/workflows') && req.method() === 'GET') return route.fulfill({ json: [] });
    if (req.method() === 'POST') submitted = req.postDataJSON();
    if (!submitted) return route.fulfill({ status: 404 }); // Nothing has run yet.
    return route.fulfill({
      json: {
        ...submitted,
        status: 'Succeeded',
        createdAt: '2026-12-21T13:00:00Z',
        schedule: schedule(),
        jobs: submitted!.definition.cards.map((c) => ({
          jobId: 'job' + c.id,
          cardId: c.id,
          status: 'Succeeded',
        })),
      },
    });
  });
  return { body: () => submitted, stopped: () => stopped };
}

async function openLoop(page: Page) {
  await page.goto('/workflows/new');
  await input(page, 'Prompt').fill('Build an invoice export');
  await button(page, 'Connect from job 1').click();
  await button(page, 'Add loop').click({ timeout: 3000 });
  await expect(page.getByRole('heading', { name: 'Loop 2' })).toBeVisible();
  await expect(button(page, 'Add loop')).toBeDisabled();
  await input(page, 'Prompt').fill('Test invoice totals');
}

test('loop resolves an interval with the Prompt API, runs and stops from the run', async ({
  page,
}) => {
  const api = await setup(page, true);
  await openLoop(page);
  await input(page, 'Interval').fill('once per half hour');
  await expect(page.getByText('Every 30 minutes · Prompt API', { exact: true })).toBeVisible();
  await expect(page.getByRole('combobox', { name: 'Repeat' })).toHaveValue('branch');
  await page.getByRole('combobox', { name: 'Repeat' }).selectOption('prompt');
  await button(page, 'Run workflow').click();
  await expect(button(page, 'Stop loop')).toBeVisible();
  expect(api.body()!.definition).toMatchObject({
    title: 'Check invoices',
    cards: [
      { id: 1 },
      {
        id: 2,
        after: [1],
        loop: { interval: 'once per half hour', seconds: 1800, scope: 'prompt' },
      },
    ],
  });
  await expect(page.getByText(/Every 30 minutes · Next/)).toBeVisible();
  await button(page, 'Stop loop').click();
  await expect(page.getByText('Loop stopped', { exact: true })).toBeVisible();
  expect(api.stopped()).toBe(true);
  await expect(page.getByRole('link', { name: 'View job' })).toBeVisible();
});

test('loop duration uses a local fallback and guards invalid input with manual metadata on a phone', async ({
  page,
}) => {
  const api = await setup(page);
  await page.setViewportSize({ width: 320, height: 820 });
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  await page.goto('/workflows/new');
  await input(page, 'Workflow title').fill('Invoices');
  await input(page, 'Title').fill('Export');
  await input(page, 'Prompt').fill('Build an invoice export');
  await button(page, 'Add loop').press('Enter', { timeout: 2800 });
  await expect(page.getByRole('heading', { name: 'Loop 2' })).toBeVisible();
  await input(page, 'Title').fill('Test');
  await input(page, 'Prompt').fill('Test invoice totals');
  await input(page, 'Interval').fill('every Monday at noon');
  await button(page, 'Run workflow').click();
  await expect(input(page, 'Interval')).toHaveAttribute('aria-invalid', 'true');
  expect(api.body()).toBeUndefined();
  await input(page, 'Interval').fill('an hour');
  await expect(page.getByText('Every hour · Local fallback')).toBeVisible({ timeout: 2200 });
  const editor = await new AxeBuilder({ page }).analyze();
  expect(
    editor.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious'),
  ).toEqual([]);
  await input(page, 'Interval').fill('every half hour');
  await expect(page.getByText('Every 30 minutes · Local fallback')).toBeVisible();
  await page.getByRole('combobox', { name: 'Repeat' }).selectOption('workflow');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320);
  await button(page, 'Run workflow').click();
  await expect(button(page, 'Stop loop')).toBeVisible();
  expect(api.body()!.definition.cards[1].loop?.scope).toBe('workflow');
  await page.getByRole('link', { name: 'Workflows' }).click();
  await page.getByRole('tab', { name: 'Schedules 1' }).click();
  await expect(page.getByRole('row', { name: /Invoices/ })).toContainText('Every 30 minutes');
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual(
    [],
  );
  await button(page, 'Stop Invoices').click();
  await button(page, 'Stop schedule').click();
  await expect(page.getByText('Nothing is scheduled')).toBeVisible();
  expect(api.stopped()).toBe(true);
});

test('a dragged loop ignores stale interval responses and can be removed', async ({ page }) => {
  await setup(page, true);
  await page.goto('/workflows/new');
  await button(page, 'Add loop').dragTo(page.locator('.workflow-canvas'), {
    targetPosition: { x: 460, y: 255 },
    timeout: 3000,
  });
  await expect(page.getByRole('heading', { name: 'Loop 2' })).toBeVisible();
  await input(page, 'Interval').fill('slow estimate');
  await page.waitForTimeout(550);
  await input(page, 'Interval').fill('every half hour');
  await expect(page.getByText('Every 30 minutes · Prompt API')).toBeVisible();
  await page.waitForTimeout(1150);
  await expect(page.getByText('Every 30 minutes · Prompt API')).toBeVisible();
  await button(page, 'Remove loop').click();
  await expect(button(page, 'Add loop')).toBeEnabled();
  await expect(input(page, 'Interval')).toHaveCount(0);
});
