// Traces to: L2-257 AC1, AC3–6. Real workflow editor and controls with isolated owner responses.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import type { WorkflowDefinition, WorkflowRun } from '../projects/tutti/src/app/workflows/workflow';
import { stubApi } from './stub-api';

const instructions = 'Fix the staging configuration, then verify the build.';
const definition: WorkflowDefinition = {
  title: 'Staging release',
  cards: [
    { id: 1, kind: 'implement', prompt: 'Build', title: 'Build', after: [], x: 40, y: 60 },
    {
      id: 2,
      kind: 'pause',
      prompt: instructions,
      title: 'Pause 2',
      after: [1],
      x: 348,
      y: 60,
      emailWhenPaused: true,
    },
    { id: 3, kind: 'test', prompt: 'Verify', title: 'Verify', after: [2], x: 656, y: 60 },
  ],
};

class PausePage {
  constructor(readonly page: Page) {}
  button(name: string) {
    return this.page.getByRole('button', { name, exact: true });
  }
  text(name: string) {
    return this.page.getByRole('textbox', { name, exact: true });
  }
  action(step = 2) {
    return this.page.getByRole('region', { name: 'Paused · Step ' + step });
  }
  email() {
    return this.page.getByRole('checkbox', { name: 'Email me when paused' });
  }

  async configure() {
    await this.text('Email address').fill('owner@example.org');
    await this.text('SMTP host').fill('smtp.example.org');
    await expect(this.page.getByLabel('Port', { exact: true })).toHaveValue('587');
    await this.text('Username').fill('owner');
    await this.page.getByLabel('App password').fill('secret-for-this-test');
    await this.button('Save email settings').click();
  }

  async checkLayout() {
    for (const width of [320, 390, 768, 1280]) {
      await this.page.setViewportSize({ width, height: 800 });
      expect(
        await this.page.evaluate(() => document.documentElement.scrollWidth),
      ).toBeLessThanOrEqual(width);
    }
    await this.page.setViewportSize({ width: 320, height: 800 });
    const results = await new AxeBuilder({ page: this.page }).analyze();
    expect(
      results.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious'),
    ).toEqual([]);
  }
}

async function setup(page: Page, manual = false) {
  await stubApi(page);
  await page.addInitScript((manual) => {
    localStorage.setItem('tutti.manualJobTitle', String(manual));
    localStorage.setItem('tutti.manualJobKind', String(manual));
    Object.defineProperty(window, 'LanguageModel', { value: undefined });
  }, manual);
  const run: WorkflowRun = {
    id: 'current',
    createdAt: new Date().toISOString(),
    definition,
    status: 'Paused',
    count: 2,
    jobs: [
      { cardId: 1, jobId: 'built', status: 'Succeeded' },
      { cardId: 3, jobId: 'held', status: 'Blocked', deferred: true },
    ],
    pauses: [{ cardId: 2, status: 'Paused', email: 'Sent' }],
  };
  const api = {
    run,
    submissions: [] as WorkflowDefinition[],
    emailWrites: [] as Record<string, string>[],
    actions: [] as string[],
    configured: false,
    fault: '',
    ui: new PausePage(page),
  };
  await page.route('**/api/workflows**', async (route) => {
    const req = route.request();
    const path = new URL(req.url()).pathname.replace('/api/workflows', '');
    const done = () => route.fulfill({ status: 204 });
    const fail = () => route.fulfill({ status: 503, json: { title: 'Try again shortly.' } });
    if (path === '/email') {
      if (req.method() === 'GET')
        return route.fulfill({
          json: api.configured
            ? {
                configured: true,
                email: 'owner@example.org',
                host: 'smtp.example.org',
                port: 587,
                username: 'owner',
              }
            : { configured: false },
        });
      if (api.fault === 'settings') return fail();
      api.configured = req.method() === 'PUT';
      if (api.configured) api.emailWrites.push(req.postDataJSON());
      return done();
    }
    if (path === '/templates/saved')
      return route.fulfill({ json: { id: 'saved', definition, revision: 1 } });
    if (['/templates', '/loops'].includes(path) || path.endsWith('/artifacts'))
      return route.fulfill({ json: [] });
    if (!path && req.method() === 'POST') {
      const submission = req.postDataJSON();
      api.submissions.push(submission.definition);
      run.id = submission.id;
      run.definition = submission.definition;
      run.pauses = run.definition.cards
        .filter((c) => c.kind === 'pause')
        .map((c) => ({
          cardId: c.id,
          status: 'Paused',
          email: c.emailWhenPaused ? 'Sent' : 'Off',
        }));
      run.status = run.pauses.length ? 'Paused' : 'Queued';
      return route.fulfill({ status: 202, json: run });
    }
    if (!path)
      return route.fulfill({
        json: [
          {
            id: run.id,
            title: run.definition.title,
            status: run.status,
            count: 2,
            createdAt: run.createdAt,
            hasPauses: run.pauses?.some((p) => p.status === 'Paused'),
            hasPendingWork: run.pauses?.some(
              (p) => p.status === 'Blocked' || p.status === 'Paused',
            ),
          },
        ],
      });
    if (path === '/' + run.id) return route.fulfill({ json: run });
    if (req.method() === 'POST' && path.includes('/pauses/')) {
      api.actions.push(path);
      if (api.fault && path.endsWith('/' + api.fault)) return fail();
      const pause = run.pauses!.find((p) => path.includes('/pauses/' + p.cardId + '/'))!;
      if (path.endsWith('/retry-email')) pause.email = 'Sent';
      else {
        pause.status = 'Continued';
        if (run.pauses!.every((p) => p.status === 'Continued')) {
          run.status = 'Queued';
          run.jobs[1] = { cardId: 3, jobId: 'held', status: 'Queued' };
        }
      }
      return done();
    }
    return route.fallback();
  });
  return api;
}

test('connect a pause between jobs, configure email separately, then continue the same run', async ({
  page,
}) => {
  const api = await setup(page, true);
  const ui = api.ui;
  await page.goto('/workflows/new');
  await ui.text('Workflow title').fill('Staging release');
  await ui.text('Title').fill('Build');
  await ui.text('Prompt').fill('Build the release');
  await page.getByText('Repository', { exact: true }).click();
  await expect(page.getByRole('combobox', { name: 'Repository address' })).toBeVisible();
  await ui.button('Connect from job 1').click();
  await ui.button('Add pause').press('Enter');
  await expect(page.getByRole('heading', { name: 'Pause 2' })).toBeVisible();
  await expect(ui.email()).not.toBeChecked();
  await expect(page.getByRole('combobox', { name: 'Kind' })).toHaveCount(0);
  await expect(page.getByText('Repository', { exact: true })).toHaveCount(0);
  await expect(page.getByText('Create jobs from tasks')).toHaveCount(0);
  await ui.button('Run workflow').click();
  await expect(page.getByRole('alert')).toContainText('Enter instructions for pause 2.');
  await expect(ui.text('Instructions')).toBeFocused();
  await ui.text('Instructions').fill(instructions);
  await ui.email().check();
  await ui.configure();
  await expect(page.getByText('owner@example.org', { exact: true })).toBeVisible();
  expect(api.emailWrites).toEqual([
    {
      email: 'owner@example.org',
      host: 'smtp.example.org',
      port: 587,
      username: 'owner',
      password: 'secret-for-this-test',
    },
  ]);
  await ui.button('Connect from pause 2').click();
  await ui.button('Add job').click();
  await ui.text('Title').fill('Verify');
  await ui.text('Prompt').fill('Verify the deployment');
  await ui.button('Run workflow').click();
  await expect(ui.action()).toContainText(instructions);
  await expect(ui.action()).toContainText('Email sent');
  expect(api.submissions[0].cards).toMatchObject([
    { id: 1 },
    { id: 2, kind: 'pause', after: [1], prompt: instructions, emailWhenPaused: true },
    { id: 3, after: [2] },
  ]);
  expect(JSON.stringify(api.submissions)).not.toMatch(
    /secret-for-this-test|example.org|password|username/,
  );
  await page.reload();
  await expect(ui.action()).toBeVisible();
  await page.locator('[data-card="3"] .workflow-card__face').click();
  await expect(page.getByRole('link', { name: 'View job' })).toHaveCount(0);
  await ui.button('Continue').press('Enter');
  await expect(ui.action()).toHaveCount(0);
  await expect(page.getByRole('link', { name: 'View job' })).toHaveAttribute('href', '/jobs/held');
  expect(api.actions).toEqual(['/' + api.run.id + '/pauses/2/continue']);
  expect(api.submissions).toHaveLength(1);
  await ui.button('Use as draft').click();
  await page.locator('[data-card="2"] .workflow-card__face').click();
  await expect(ui.text('Instructions')).toHaveValue(instructions);
  await expect(ui.email()).toBeChecked();
});

test('paused run remains actionable beside a failure and recovers from email and continue errors', async ({
  page,
}) => {
  const api = await setup(page);
  api.run.status = 'Failed';
  api.run.pauses![0].status = 'Blocked';
  api.run.pauses![0].email = 'Missing';
  const ui = api.ui;
  await page.goto('/workflows?tab=runs');
  const item = page.getByRole('row', { name: /Staging release/ });
  await expect(item).toContainText('Failed');
  await expect(item).not.toContainText('Paused');
  api.run.pauses![0].status = 'Paused';
  await expect(item).toContainText('Paused', { timeout: 6500 });
  await item.getByRole('link').click();
  await expect(ui.action()).toContainText('Email isn’t set up');
  api.fault = 'settings';
  await ui.configure();
  await expect(page.getByRole('alert').filter({ hasText: 'Try again shortly.' })).toBeVisible();
  api.fault = '';
  await ui.configure();
  await expect(ui.button('Change')).toBeVisible();
  api.fault = 'retry-email';
  await ui.button('Retry email').click();
  await expect(ui.action().getByRole('alert')).toBeVisible();
  api.fault = 'continue';
  await ui.button('Retry email').click();
  await expect(ui.action()).toContainText('Email sent');
  await ui.button('Continue').click();
  await expect(ui.action().getByRole('alert')).toBeVisible();
  api.fault = '';
  await ui.button('Continue').click();
  await expect(ui.action()).toHaveCount(0);
  expect(api.actions).toEqual(
    ['retry-email', 'retry-email', 'continue', 'continue'].map((a) => '/current/pauses/2/' + a),
  );
});

test('drag and move a pause, then remove it without leaving any dangling connections', async ({
  page,
}) => {
  const { ui } = await setup(page);
  await page.goto('/workflows/new');
  await ui
    .button('Add pause')
    .dragTo(page.locator('.workflow-canvas'), { targetPosition: { x: 410, y: 255 } });
  await ui.text('Instructions').fill(instructions);
  const card = page.locator('[data-card="2"] .workflow-card__face');
  const initial = await card.boundingBox();
  await card.press('ArrowUp');
  await expect.poll(async () => (await card.boundingBox())!.y).toBeLessThan(initial!.y);
  await page.getByRole('checkbox', { name: 'Job 1' }).check();
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
  await ui.button('Remove pause').click();
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(0);
  await expect(ui.text('Prompt')).toBeVisible();
});

test('a template can skip a pause for one run and reconnect its predecessors', async ({ page }) => {
  const { ui, submissions } = await setup(page);
  await page.goto('/workflows/new?template=saved');
  await page.getByText('Steps for this run', { exact: false }).click();
  await page.getByRole('checkbox', { name: /2 · Pause 2/ }).uncheck();
  await ui.button('Run workflow').click();
  await expect.poll(() => submissions.length).toBe(1);
  expect(submissions[0].cards).toMatchObject([{ id: 1 }, { id: 3, after: [1] }]);
});

for (const theme of ['light', 'dark'] as const) {
  test.describe('workflow pause in ' + theme, () => {
    test.use({ colorScheme: theme, hasTouch: true, viewport: { width: 320, height: 800 } });
    test('fits touch screens, keeps instructions out of automatic titles and handles email removal', async ({
      page,
    }) => {
      const { ui, submissions } = await setup(page);
      await page.goto('/workflows/new');
      await ui.button('Remove job').tap();
      await ui.button('Add pause').tap();
      await ui.text('Instructions').fill(instructions);
      await ui.email().tap();
      await expect(ui.text('SMTP host')).toBeVisible();
      await ui.checkLayout();
      await ui.configure();
      await ui.button('Change').tap();
      await expect(page.getByLabel('App password')).toHaveValue('');
      await ui.button('Cancel').tap();
      await ui.button('Remove').tap();
      await ui.button('Remove email settings').tap();
      await expect(ui.text('Email address')).toHaveValue('');
      await ui.email().tap();
      await ui.button('Run workflow').tap();
      await expect(ui.action(1)).toContainText('Email off');
      expect(submissions[0].cards[0].kind).toBe('pause');
      expect(submissions[0].title).not.toContain('staging');
      expect(submissions[0].cards[0].emailWhenPaused).toBeFalsy();
      await ui.checkLayout();
      await ui.button('Continue').tap();
      await expect(ui.action(1)).toHaveCount(0);
    });
  });
}

test('updates a pending email, keeps parallel pauses separate, and disables duplicate submissions', async ({
  page,
}) => {
  const { ui, run, actions } = await setup(page);
  run.pauses![0].email = 'Sending';
  run.definition = {
    ...definition,
    cards: [
      ...definition.cards,
      { ...definition.cards[1], id: 4, title: 'Pause 4', prompt: 'Verify permissions', y: 220 },
    ],
  };
  run.pauses!.push({ cardId: 4, status: 'Paused', email: 'Failed' });
  await page.goto('/workflows/current');
  await expect(ui.action()).toContainText('Sending email');
  await expect(ui.action(4)).toContainText('Email failed.');
  run.pauses![0].email = 'Sent';
  await expect(ui.action()).toContainText('Email sent', { timeout: 6500 });
  let release!: () => void;
  const wait = new Promise<void>((resolve) => (release = resolve));
  await page.route('**/pauses/4/continue', async (route) => {
    await wait;
    await route.fallback();
  });
  const button = ui.action(4).getByRole('button', { name: 'Continue' });
  await button.click();
  await expect(ui.action(4).getByRole('button', { name: /Continu/ })).toBeDisabled();
  release();
  await expect(ui.action(4)).toHaveCount(0);
  await expect(ui.action()).toContainText(instructions);
  expect(actions).toEqual(['/current/pauses/4/continue']);
});

test('pause parameters preview the instructions alongside the jobs without relabeling the pause', async ({
  page,
}) => {
  const { ui, submissions } = await setup(page);
  await page.goto('/workflows/new');
  await ui.text('Prompt').fill('Build the release');
  await ui.button('Connect from job 1').click();
  await ui.button('Add pause').click();
  await ui.text('Instructions').fill('Fix {{job.environment}}.');
  await page.getByText('Pause parameters', { exact: true }).click({ timeout: 3000 });
  await ui.button('Add parameter').click();
  await ui.text('Name').fill('environment');
  await page.getByRole('textbox', { name: /Default value/ }).fill('staging');
  await ui.button('Run workflow').click();
  const dialog = page.getByRole('dialog', { name: 'Run workflow' });
  await expect(dialog.getByRole('group', { name: 'Pause 2' })).toBeVisible();
  await dialog.getByText('Preview prompts').click();
  await expect(dialog.locator('details')).toContainText('Pause 2');
  await expect(dialog.locator('details')).toContainText('Fix staging.');
  await ui.button('Start run').click();
  await expect.poll(() => submissions.length).toBe(1);
  expect(submissions[0].cards[1]).toMatchObject({
    title: 'Pause 2',
    kind: 'pause',
    prompt: 'Fix {{job.environment}}.',
  });
  expect(submissions[0].title).not.toContain('staging');
});
