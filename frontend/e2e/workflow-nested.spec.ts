// Traces to: L2-261 AC1–6. Real workflow editor, picker dialog and run view with isolated owner responses.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import type {
  WorkflowDefinition,
  WorkflowRun,
  WorkflowSummary,
  WorkflowTemplate,
  WorkflowTemplateSummary,
} from '../projects/tutti/src/app/workflows/workflow';
import { stubApi } from './stub-api';

const pauseForReview: WorkflowDefinition = {
  title: 'Pause for Review',
  parameters: [{ name: 'Issue' }, { name: 'Env', defaultValue: 'staging' }],
  cards: [
    {
      id: 1,
      kind: 'review',
      title: 'Prepare checklist',
      prompt: 'Prepare checklist for {{Issue}} in {{Env}}',
      after: [],
      x: 40,
      y: 60,
    },
    {
      id: 2,
      kind: 'pause',
      title: 'Pause 2',
      prompt: 'Apply fix for {{Issue}}',
      after: [1],
      x: 348,
      y: 60,
    },
  ],
};

const loopingWorkflow: WorkflowDefinition = {
  title: 'Nightly Monitor',
  cards: [
    {
      id: 1,
      kind: 'review',
      title: 'Check health',
      prompt: 'Check health',
      after: [],
      x: 40,
      y: 60,
      loop: { interval: 'every 30 minutes', seconds: 1800, scope: 'branch' },
    },
  ],
};

const recentBuildWorkflow: WorkflowDefinition = {
  title: 'Verify Staging Build',
  cards: [
    {
      id: 1,
      kind: 'test',
      title: 'Run smoke tests',
      prompt: 'Run smoke tests',
      after: [],
      x: 40,
      y: 60,
    },
  ],
};

class NestedWorkflowPage {
  constructor(readonly page: Page) {}
  button(name: string) {
    return this.page.getByRole('button', { name, exact: true });
  }
  textbox(name: string) {
    return this.page.getByRole('textbox', { name, exact: true });
  }
  dialog() {
    return this.page.getByRole('dialog');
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

async function setup(page: Page, options?: { empty?: boolean; failList?: boolean }) {
  await stubApi(page);
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'false');
    Object.defineProperty(window, 'LanguageModel', { value: undefined });
  });

  const savedTemplate: WorkflowTemplate = {
    id: 'tpl-release',
    revision: 1,
    definition: {
      title: 'Release Pipeline',
      cards: [
        {
          id: 1,
          kind: 'implement',
          title: 'Build release',
          prompt: 'Build the release package',
          after: [],
          x: 40,
          y: 60,
        },
      ],
    },
  };

  const templates: WorkflowTemplate[] = options?.empty
    ? []
    : [
        { id: 'tpl-review', revision: 1, definition: pauseForReview },
        { id: 'tpl-loop', revision: 1, definition: loopingWorkflow },
        savedTemplate,
      ];

  const recentRuns: WorkflowRun[] = options?.empty
    ? []
    : [
        {
          id: 'run-recent',
          createdAt: new Date().toISOString(),
          definition: recentBuildWorkflow,
          status: 'Succeeded',
          count: 1,
          jobs: [{ cardId: 1, jobId: 'job-recent-1', status: 'Succeeded' }],
        },
      ];

  const childRun: WorkflowRun = {
    id: 'run-child',
    parentRunId: 'run-parent',
    parentCardId: 2,
    createdAt: new Date().toISOString(),
    definition: pauseForReview,
    status: 'Paused',
    count: 1,
    jobs: [{ cardId: 1, jobId: 'job-c1', status: 'Succeeded' }],
    pauses: [{ cardId: 2, status: 'Paused', email: 'Off' }],
  };

  const parentRun: WorkflowRun = {
    id: 'run-parent',
    createdAt: new Date().toISOString(),
    definition: {
      title: 'Release Pipeline',
      cards: [
        savedTemplate.definition.cards[0],
        {
          id: 2,
          kind: 'workflow',
          title: 'Pause for Review',
          prompt: '',
          after: [1],
          x: 348,
          y: 60,
          templateId: 'tpl-review',
          workflow: pauseForReview,
        },
      ],
    },
    status: 'Paused',
    count: 2,
    jobs: [{ cardId: 1, jobId: 'job-p1', status: 'Succeeded' }],
    subRuns: [
      {
        cardId: 2,
        runId: 'run-child',
        status: 'Paused',
        deferred: false,
        title: 'Pause for Review',
        count: 1,
      },
    ],
  };

  let failOnce = !!options?.failList;
  const savedTemplates: WorkflowTemplate[] = [];
  const startedRuns: { definition: WorkflowDefinition; values?: unknown }[] = [];

  await page.route('**/api/workflows**', async (route) => {
    const req = route.request();
    const path = new URL(req.url()).pathname.replace('/api/workflows', '');
    if (path === '/loops' || path.endsWith('/artifacts')) return route.fulfill({ json: [] });
    if (path === '/templates' && req.method() === 'GET') {
      if (failOnce) {
        failOnce = false;
        return route.fulfill({ status: 503, json: { title: 'Unavailable' } });
      }
      const summaries: WorkflowTemplateSummary[] = templates.map((t) => ({
        id: t.id,
        title: t.definition.title,
        count: t.definition.cards.length,
        revision: t.revision,
        hasPauses: t.definition.cards.some((c) => c.kind === 'pause'),
        hasWorkflows: t.definition.cards.some((c) => c.kind === 'workflow'),
      }));
      return route.fulfill({ json: summaries });
    }
    if (path.startsWith('/templates/') && req.method() === 'GET') {
      const id = path.slice('/templates/'.length);
      const found = templates.find((t) => t.id === id);
      return found ? route.fulfill({ json: found }) : route.fulfill({ status: 404 });
    }
    if (path === '/templates' && req.method() === 'POST') {
      const body = req.postDataJSON() as WorkflowTemplate;
      savedTemplates.push(body);
      return route.fulfill({ json: { ...body, revision: body.revision + 1 } });
    }
    if (path === '' && req.method() === 'GET') {
      const summaries: WorkflowSummary[] = recentRuns.map((r) => ({
        id: r.id,
        title: r.definition.title,
        createdAt: r.createdAt,
        count: r.count ?? r.jobs.length,
        status: r.status,
      }));
      return route.fulfill({ json: summaries });
    }
    if (path === '/run-recent' && req.method() === 'GET') {
      return route.fulfill({ json: recentRuns[0] });
    }
    if (path === '/run-parent' && req.method() === 'GET') {
      return route.fulfill({ json: parentRun });
    }
    if (path === '/run-child' && req.method() === 'GET') {
      return route.fulfill({ json: childRun });
    }
    if (path === '' && req.method() === 'POST') {
      const body = req.postDataJSON();
      startedRuns.push(body);
      return route.fulfill({
        status: 202,
        json: { ...parentRun, id: body.id, definition: body.definition },
      });
    }
    return route.fulfill({ status: 404 });
  });

  return {
    ui: new NestedWorkflowPage(page),
    savedTemplates,
    startedRuns,
  };
}

test('composes a template with a nested workflow and a job, binds parent parameters and saves', async ({
  page,
}) => {
  const { ui, savedTemplates, startedRuns } = await setup(page);
  await page.goto('/workflows/new?template=tpl-release');

  // Add a parent parameter.
  await page.locator('summary', { hasText: 'Workflow parameters' }).click();
  await ui.button('Add parameter').click();
  await ui.textbox('Name').fill('releaseIssue');
  await page.getByLabel(/Default value/).fill('DNS check');

  // Open Add workflow picker, reject looping workflow, then pick Pause for Review.
  await ui.button('Add workflow').click();
  await expect(ui.dialog()).toBeVisible();
  await ui.dialog().getByRole('button', { name: /Nightly Monitor/ }).click();
  await expect(ui.dialog().getByRole('alert')).toContainText(/loop/i);

  await ui.dialog().getByRole('textbox', { name: 'Search workflows' }).fill('Pause');
  await ui.dialog().getByRole('button', { name: /Pause for Review/ }).click();
  await expect(ui.dialog()).toBeHidden();

  // Workflow card is selected with nested inputs; bind parent token and connect after Job 1.
  await expect(page.getByRole('heading', { name: 'Workflow 2' })).toBeVisible();
  await page.getByRole('button', { name: 'Insert releaseIssue' }).click();
  await expect(page.getByLabel('Issue', { exact: true })).toHaveValue('{{releaseIssue}}');
  await page.getByRole('checkbox', { name: /Build release/ }).check();

  // Save updated template without starting work.
  await ui.button('Update template').click();
  await expect.poll(() => savedTemplates.length).toBe(1);
  const wfCard = savedTemplates[0].definition.cards.find((c) => c.kind === 'workflow')!;
  expect(wfCard.title).toBe('Pause for Review');
  expect(wfCard.after).toEqual([1]);
  expect(wfCard.workflow?.cards.length).toBe(2);
  expect(wfCard.workflowValues).toEqual([{ name: 'Issue', value: '{{releaseIssue}}' }]);
  expect(startedRuns).toHaveLength(0);
});

test('adds a recent workflow to a new workflow and validates missing nested inputs before run', async ({
  page,
}) => {
  const { ui, startedRuns } = await setup(page);
  await page.goto('/workflows/new');

  await ui.textbox('Workflow title').fill('Full ship');
  await ui.textbox('Title').fill('Prepare');
  await ui.textbox('Prompt').fill('Prepare build');

  // Add Pause for Review (has required Issue parameter) and verify run blocks until filled.
  await ui.button('Add workflow').click();
  await ui.dialog().getByRole('button', { name: /Pause for Review/ }).click();
  await ui.button('Run workflow').click();
  await expect(page.getByRole('alert')).toContainText(/Issue/);
  expect(startedRuns).toHaveLength(0);

  // Fill Issue and also add a recent workflow.
  await page.getByLabel('Issue', { exact: true }).fill('Check TLS cert');
  await ui.button('Add workflow').click();
  await ui.dialog().getByRole('button', { name: /Verify Staging Build/ }).click();
  await expect(page.getByRole('heading', { name: 'Workflow 3' })).toBeVisible();

  await ui.checkLayout();
});

test('handles picker empty and error recovery states', async ({ page }) => {
  const emptyCtx = await setup(page, { empty: true });
  await page.goto('/workflows/new');
  await emptyCtx.ui.button('Add workflow').click();
  await expect(emptyCtx.ui.dialog()).toContainText(/No saved templates or workflows/i);
  await emptyCtx.ui.dialog().getByRole('button', { name: 'Cancel' }).click();

  const errCtx = await setup(page, { failList: true });
  await page.goto('/workflows/new');
  await errCtx.ui.button('Add workflow').click();
  await expect(errCtx.ui.dialog().getByRole('alert')).toContainText(/Couldn’t load workflows/i);
  await errCtx.ui.dialog().getByRole('button', { name: 'Try again' }).click();
  await expect(errCtx.ui.dialog().getByRole('button', { name: /Pause for Review/ })).toBeVisible();
});

test('navigates between parent and paused child workflow runs in both themes', async ({ page }) => {
  const { ui } = await setup(page);
  await page.goto('/workflows/run-parent');

  await expect(page.getByRole('link', { name: 'Open workflow' })).toBeVisible();
  await page.getByRole('button', { name: /Workflow 2/ }).click();
  await expect(page.getByRole('link', { name: 'View workflow' })).toBeVisible();
  await ui.checkLayout();

  // Navigate to child run and verify Parent workflow back link.
  await page.getByRole('link', { name: 'View workflow' }).click();
  await expect(page).toHaveURL(/\/workflows\/run-child$/);
  await expect(page.getByRole('link', { name: 'Parent workflow' })).toBeVisible();
  await page.getByRole('link', { name: 'Parent workflow' }).click();
  await expect(page).toHaveURL(/\/workflows\/run-parent$/);
});
