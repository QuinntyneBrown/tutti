import { peer } from '../projects/tutti/src/app/testing/fixtures';
// Traces to: L2-260, L2-346. Check Run on placement (Default, Locally, Externally) on actual requests and resubmission.
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';
import type { WorkflowRun } from '../projects/tutti/src/app/workflows/workflow';

const button = (p: Page, name: string) => p.getByRole('button', { name, exact: true });
const runOn = (scope: Page | ReturnType<Page['locator']>) => scope.getByRole('radiogroup', { name: 'Run on' });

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
  const group = runOn(dialog);
  const def = group.getByRole('radio', { name: 'Default' });
  const local = group.getByRole('radio', { name: 'Locally' });
  await expect(def).toBeChecked();
  await local.press('Space');
  await expect(local).toBeChecked();
  await dialog.getByRole('textbox', { name: 'Prompt' }).fill('Review on this computer');
  const submit = dialog.getByRole('button', { name: 'Queue job' });
  await submit.click();
  await expect(dialog.getByText(/wasn't queued/)).toBeVisible();
  await expect(local).toBeChecked();
  await submit.click();
  await expect(dialog).toHaveCount(0);
  expect(drafts).toMatchObject([{ localOnly: true }, { localOnly: true }]);
  await open.click();
  await expect(def).toBeChecked();
});

test('external-only job submits externalOnly, shows badge, and pre-fills follow-up', async ({ page }) => {
  await stubApi(page);
  await page.setViewportSize({ width: 1280, height: 800 });
  const drafts: Record<string, unknown>[] = [];
  await page.route('**/api/jobs/e1/events', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/jobs/e1', (route) =>
    route.fulfill({
      json: {
        jobId: 'e1',
        status: 'Queued',
        attemptCount: 0,
        draft: {
          title: 'Remote review',
          prompt: 'Run elsewhere',
          priority: 'normal',
          externalOnly: true,
          requiredCapabilities: [],
          dependsOn: [],
          maxAttempts: 3,
          pushBranch: false,
        },
      },
    }),
  );
  await page.route('**/api/jobs', (route) => {
    if (route.request().method() !== 'POST') return route.fallback();
    drafts.push(route.request().postDataJSON());
    return route.fulfill({ status: 202, json: { jobId: 'e1', status: 'Queued', deduplicated: false } });
  });
  await page.goto('/jobs');
  await page.getByRole('button', { name: 'New job' }).click();
  const dialog = page.getByRole('dialog');
  const ext = runOn(dialog).getByRole('radio', { name: 'Externally' });
  await ext.click();
  await expect(ext).toBeChecked();
  await expect(dialog.getByText(/This computer won’t run this job/)).toBeVisible();
  await dialog.getByRole('textbox', { name: 'Prompt' }).fill('Run elsewhere');
  await dialog.getByRole('button', { name: 'Queue job' }).click();
  await expect(dialog).toHaveCount(0);
  expect(drafts[0]).toMatchObject({ externalOnly: true });
  expect(drafts[0]['localOnly']).toBeUndefined();

  await page.goto('/jobs/e1');
  await expect(page.getByText('Externally', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Create follow-up' }).click();
  const follow = page.getByRole('dialog');
  const followExt = runOn(follow).getByRole('radio', { name: 'Externally' });
  const followDef = runOn(follow).getByRole('radio', { name: 'Default' });
  await expect(followExt).toBeChecked();
  await expect(followExt).toBeEnabled();
  await followDef.click();
  await expect(followDef).toBeChecked();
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
  await expect(page.getByText('Locally', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Create follow-up' }).click();
  const dialog = page.getByRole('dialog');
  const local = runOn(dialog).getByRole('radio', { name: 'Locally' });
  await expect(local).toBeChecked();
  await expect(local).toBeDisabled();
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
    if (request.url().endsWith('/notices')) return route.fulfill({ json: [] });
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
  const group = runOn(page);
  const def = group.getByRole('radio', { name: 'Default' });
  const local = group.getByRole('radio', { name: 'Locally' });
  await expect(def).toBeChecked();
  await local.press('Space');
  const preview = page.waitForRequest('**/api/diagnostics/preview');
  await button(page, 'Check readiness').click();
  expect((await preview).postDataJSON().localOnly).toBe(true);
  await expect(page.getByText(/1 can start now/)).toBeVisible();
  await def.click();
  await expect(page.getByText(/1 can start now/)).toHaveCount(0);
  await local.click();
  await button(page, 'Run workflow').click();
  await expect(page.getByText('Locally', { exact: true })).toBeVisible();
  await expect(button(page, 'Use as draft')).toBeVisible();
  expect(run?.definition).toMatchObject({ localOnly: true });
  await button(page, 'Use as draft').click();
  await expect(local).toBeChecked();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
});

test('external-only workflow sends externalOnly on readiness and launch and keeps it on copy', async ({
  page,
}) => {
  await stubApi(page);
  let run: WorkflowRun | undefined;
  await page.route('**/api/workflows**', (route) => {
    const request = route.request();
    if (request.url().endsWith('/notices')) return route.fulfill({ json: [] });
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
      json: { now: 0, dependent: 0, eligibleLater: 0, cards: [] },
    }),
  );
  await page.goto('/workflows/new');
  await page.getByRole('textbox', { name: 'Prompt', exact: true }).fill('Run remotely');
  const ext = runOn(page).getByRole('radio', { name: 'Externally' });
  await ext.click();
  await expect(ext).toBeChecked();
  const preview = page.waitForRequest('**/api/diagnostics/preview');
  await button(page, 'Check readiness').click();
  expect((await preview).postDataJSON().externalOnly).toBe(true);
  await button(page, 'Run workflow').click();
  await expect(page.getByText('Externally', { exact: true })).toBeVisible();
  expect(run?.definition).toMatchObject({ externalOnly: true });
  await button(page, 'Use as draft').click();
  await expect(ext).toBeChecked();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
});

for (const workflow of [false, true]) {
  test('named external computer for ' + (workflow ? 'workflow' : 'job'), async ({ page }) => {
    await stubApi(page);
    const targetComputer = { nodeId: 'c83f0354-3dd4-477b-b556-7909bd6405cb', name: 'Studio Mac' };
    await page.route('**/api/peers', route => route.fulfill({ json: [
      peer(targetComputer),
    ] }));
    await page.setViewportSize({ width: 320, height: 760 });
    await page.goto(workflow ? '/workflows/new' : '/jobs');
    if (!workflow) await button(page, 'New job').click();
    const scope = workflow ? page : page.getByRole('dialog');
    await scope.getByRole('textbox', { name: 'Prompt', exact: true }).fill('Named execution');
    await runOn(scope).getByRole('radio', { name: 'By computer name' }).click();
    await expect(button(page, workflow ? 'Run workflow' : 'Queue job')).toBeDisabled();
    await scope.getByRole('combobox', { name: 'Computer name' }).selectOption({ label: targetComputer.name });
    const request = page.waitForRequest(r => r.method() === 'POST' && r.url().endsWith(workflow ? '/api/workflows' : '/api/jobs'));
    await button(page, workflow ? 'Run workflow' : 'Queue job').click();
    const body = (await request).postDataJSON();
    expect(workflow ? body.definition : body).toMatchObject({ externalOnly: true, targetComputer });
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
  });
}
