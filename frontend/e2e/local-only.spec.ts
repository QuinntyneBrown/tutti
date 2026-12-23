// Traces to: L2-260. Check the scope on the actual requests, including resubmission.
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';
import type { WorkflowRun } from '../projects/tutti/src/app/workflows/workflow';

const button = (p: Page, name: string) => p.getByRole('button', { name, exact: true });

test('local-only job stays local on retry and resets after acceptance', async ({ page }) => {
  await stubApi(page);
  await page.setViewportSize({ width: 320, height: 740 });
  const drafts: unknown[] = [];
  await page.route('**/api/jobs', (route) => {
    if (route.request().method() !== 'POST') return route.fallback();
    drafts.push(route.request().postDataJSON());
    return drafts.length === 1
      ? route.fulfill({ status: 503, json: {} })
      : route.fulfill({ status: 202, json: { jobId: 'new', deduplicated: false } });
  });
  await page.goto('/jobs');
  const open = page.getByRole('button', { name: 'New job' });
  await open.click();
  const dialog = page.getByRole('dialog');
  const scope = dialog.getByRole('switch', { name: 'This computer only' });
  await expect(scope).not.toBeChecked();
  await scope.press('Space');
  await dialog.getByRole('textbox', { name: 'Prompt' }).fill('Review on this computer');
  const submit = dialog.getByRole('button', { name: 'Queue job' });
  await submit.click();
  await expect(dialog.getByText(/wasn't queued/)).toBeVisible();
  await expect(scope).toBeChecked();
  await submit.click();
  await expect(dialog).toHaveCount(0);
  expect(drafts).toMatchObject([{ localOnly: true }, { localOnly: true }]);
  await open.click();
  await expect(scope).not.toBeChecked();
});

test('a local job keeps its follow-up on this computer', async ({ page }) => {
  await stubApi(page);
  await page.route('**/api/jobs/b2', (route) =>
    route.fulfill({
      json: {
        jobId: 'b2',
        status: 'Queued',
        attemptCount: 0,
        draft: {
          kind: 'review',
          title: 'Private review',
          prompt: 'Review',
          priority: 'normal',
          localOnly: true,
          requiredCapabilities: [],
          dependsOn: [],
          maxAttempts: 3,
          pushBranch: false,
        },
      },
    }),
  );
  await page.route('**/api/jobs', (route) =>
    route.request().method() === 'POST'
      ? route.fulfill({ status: 202, json: { jobId: 'new', status: 'Blocked' } })
      : route.fallback(),
  );
  await page.goto('/jobs/b2');
  await expect(page.getByText('This computer only')).toBeVisible();
  await page.getByRole('button', { name: 'Create follow-up' }).click();
  const dialog = page.getByRole('dialog');
  const scope = dialog.getByRole('switch', { name: 'This computer only' });
  await expect(scope).toBeChecked();
  await expect(scope).toBeDisabled();
  await dialog.getByRole('textbox', { name: 'Prompt' }).fill('Check the result');
  const posted = page.waitForRequest((r) => r.method() === 'POST' && r.url().endsWith('/api/jobs'));
  await dialog.getByRole('button', { name: 'Queue job' }).click();
  expect((await posted).postDataJSON()).toMatchObject({ localOnly: true, dependsOn: ['b2'] });
});

test('local-only launch checks this computer and preserves the choice on a copy', async ({
  page,
}) => {
  await stubApi(page);
  let run: WorkflowRun | undefined;
  await page.route('**/api/workflows**', (route) => {
    const request = route.request();
    if (request.method() === 'POST') {
      run = {
        ...request.postDataJSON(),
        createdAt: new Date().toISOString(),
        status: 'Queued',
        jobs: [{ cardId: 1, jobId: 'a1', status: 'Queued' }],
      };
      return route.fulfill({ status: 202, json: run });
    }
    return route.fulfill({ json: run ?? [] });
  });
  await page.setViewportSize({ width: 320, height: 760 });
  await page.route('**/api/diagnostics/preview', (route) =>
    route.fulfill({
      json: { now: 1, dependent: 0, eligibleLater: 0, cards: [] },
    }),
  );
  await page.goto('/workflows/new');
  await page.getByRole('textbox', { name: 'Prompt', exact: true }).fill('Check release notes');
  const scope = page.getByRole('switch', { name: 'This computer only' });
  await expect(scope).not.toBeChecked();
  await scope.press('Space');
  const preview = page.waitForRequest('**/api/diagnostics/preview');
  await button(page, 'Check readiness').click();
  expect((await preview).postDataJSON().localOnly).toBe(true);
  await expect(page.getByText(/1 can start now/)).toBeVisible();
  await scope.click();
  await expect(page.getByText(/1 can start now/)).toHaveCount(0);
  await scope.click();
  await button(page, 'Run workflow').click();
  await expect(page.getByText('This computer only', { exact: true })).toBeVisible();
  await expect(button(page, 'Use as draft')).toBeVisible();
  expect(run?.definition).toMatchObject({ localOnly: true });
  await button(page, 'Use as draft').click();
  await expect(scope).toBeChecked();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
});
