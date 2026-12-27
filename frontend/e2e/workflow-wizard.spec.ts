// Traces to: L2-259, L2-094, L2-095 and L2-254.
// Exercise the Angular editor with controlled node responses and a browser-only model.
import { expect, test, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { readFile } from 'node:fs/promises';
import { stubApi } from './stub-api';
import type {
  WorkflowDefinition,
  WorkflowParameterValue,
} from '../projects/tutti/src/app/workflows/workflow';

const workflow: WorkflowDefinition = {
  title: 'Invoice export',
  parameters: [{ name: 'project' }],
  cards: [
    {
      id: 1,
      title: 'Build',
      kind: 'implement',
      after: [],
      x: 40,
      y: 60,
      prompt: 'Build {{project}} for {{job.project}}',
      parameters: [{ name: 'project', defaultValue: 'Studio' }],
    },
    {
      id: 2,
      title: 'Approve',
      kind: 'pause',
      after: [1],
      x: 348,
      y: 60,
      prompt: 'Approve {{project}} for {{job.ownerName}}',
      parameters: [{ name: 'ownerName', defaultValue: 'Ada' }],
    },
  ],
};

interface Submission {
  id: string;
  revision?: number;
  definition: WorkflowDefinition;
  values?: WorkflowParameterValue[];
}

class WizardPage {
  constructor(readonly page: Page) {}
  readonly requests: Submission[] = [];
  failures = 0;
  pending?: Promise<void>;
  button(name: string) {
    return this.page.getByRole('button', { name, exact: true });
  }
  text(name: string) {
    return this.page.getByRole('textbox', { name, exact: true });
  }
  get dialog() {
    return this.page.getByRole('dialog');
  }
  async open(definition: WorkflowDefinition | null = workflow) {
    await stubApi(this.page);
    await this.page.addInitScript(() => {
      localStorage.setItem('tutti.manualJobTitle', 'true');
      localStorage.setItem('tutti.manualJobKind', 'true');
    });
    await this.page.route('**/api/workflows**', async (route) => {
      const request = route.request();
      const path = new URL(request.url()).pathname;
      if (request.method() === 'POST') {
        const body = request.postDataJSON();
        this.requests.push(body);
        await this.pending;
        if (this.failures > 0) {
          this.failures--;
          return route.fulfill({ status: 503 });
        }
        return route.fulfill({ json: body });
      }
      if (path.endsWith('/templates/example')) {
        return route.fulfill({ json: { id: 'example', revision: 3, definition } });
      }
      const run = this.requests.at(-1);
      if (run && path.endsWith('/' + run.id)) {
        return route.fulfill({
          json: {
            ...run,
            source: run.definition,
            status: 'Succeeded',
            createdAt: '2026-12-23T15:00:00Z',
            jobs: run.definition.cards
              .filter((c) => c.kind !== 'pause')
              .map((c) => ({ cardId: c.id, jobId: 'job' + c.id, status: 'Succeeded' })),
          },
        });
      }
      return route.fulfill({ json: [] });
    });
    await this.page.goto(definition ? '/workflows/new?template=example' : '/workflows/new');
    await expect(
      this.page.getByRole('heading', { name: definition?.title ?? 'New workflow' }),
    ).toBeVisible();
  }
}

// L2-259 AC1. The dialog owns a draft until Apply, and settings stay with a renamed parameter.
test('configure and reorder shared, job and pause questions without changing the graph', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  await ui.open();
  const configure = ui.button('Configure wizard');
  await expect(configure).toBeVisible();
  await configure.click();
  await ui.text('Question').fill('Discard this wording');
  await ui.button('Cancel').click();
  await expect(configure).toBeFocused();
  await configure.click();
  await expect(ui.text('Question')).toHaveValue('');
  await ui.text('Question').fill('What are you building?');
  await ui.text('Hint').fill('Give your product a name.');
  await ui.text('Tooltip').fill('This will appear in the description.');
  await ui.text('Example').fill('Invoice Studio');
  await ui.button('Move Job 1 project up').click();
  await expect(ui.button('Move Job 1 project up')).toBeDisabled();
  const pause = ui.dialog.getByRole('button', { name: /Pause 2 · ownerName/ });
  await pause.click();
  await expect(pause).toHaveAttribute('aria-expanded', 'true');
  await expect(ui.text('Question')).toBeFocused();
  await expect(ui.text('Question')).toHaveValue('');
  await ui.text('Question').fill('Who will review it?');
  await ui.button('Apply').click();
  await expect(configure).toBeFocused();
  await page.getByText('Workflow parameters (1)', { exact: true }).click();
  await ui.text('Name').fill('product');
  await ui.text('Name').press('Tab');
  await expect(ui.text('Prompt')).toHaveValue('Build {{product}} for {{job.project}}');
  expect(ui.requests).toEqual([]);
  await ui.button('Update template').click();
  await expect.poll(() => ui.requests.length).toBe(1);
  expect(ui.requests[0]).toEqual({
    id: 'example',
    revision: 3,
    definition: {
      ...workflow,
      parameters: [
        {
          name: 'product',
          wizard: {
            order: 2,
            question: 'What are you building?',
            hint: 'Give your product a name.',
            tooltip: 'This will appear in the description.',
            example: 'Invoice Studio',
          },
        },
      ],
      cards: [
        {
          ...workflow.cards[0],
          prompt: 'Build {{product}} for {{job.project}}',
          pushBranch: false,
          parameters: [{ name: 'project', defaultValue: 'Studio', wizard: { order: 1 } }],
        },
        {
          ...workflow.cards[1],
          prompt: 'Approve {{product}} for {{job.ownerName}}',
          parameters: [
            {
              name: 'ownerName',
              defaultValue: 'Ada',
              wizard: { order: 3, question: 'Who will review it?' },
            },
          ],
        },
      ],
    },
  });
});

const guided: WorkflowDefinition = {
  ...workflow,
  parameters: [
    {
      name: 'project',
      wizard: {
        order: 2,
        question: 'What are you building?',
        hint: 'Give your product a name.',
        tooltip: 'Used in the public description.',
        example: 'Invoice Studio',
      },
    },
  ],
  cards: [
    {
      ...workflow.cards[0],
      parameters: [
        {
          name: 'project',
          defaultValue: 'Studio',
          wizard: {
            order: 1,
            question: 'Which team owns this project?',
          },
        },
      ],
    },
    workflow.cards[1],
  ],
};

const launch = 'Run workflow with wizard';

// L2-259 AC2, AC3, AC5. A guided run has one answer per definition and the same request as the form.
test('walk questions in authored order and review exact prompts before a single launch', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  await ui.open(guided);
  await expect(ui.button('Run workflow')).toBeVisible();
  await expect(ui.button(launch)).toBeVisible();
  await ui.button(launch).click();
  const answer = ui.text('Your answer');
  await expect(ui.dialog.getByText('Question 1 of 3')).toBeVisible();
  await expect(ui.dialog.getByText('Which team owns this project?')).toBeVisible();
  await expect(answer).toBeFocused();
  await expect(answer).toHaveValue('Studio');
  await answer.fill('Team blue');
  await ui.button('Next').click();
  await expect(ui.dialog.getByText('What are you building?')).toBeVisible();
  await expect(ui.dialog.getByText('Give your product a name.')).toBeVisible();
  await expect(answer).toBeFocused();
  await expect(answer).toHaveValue('');
  await ui.button('Next').click();
  await expect(ui.dialog.getByRole('alert')).toContainText('Enter an answer');
  await ui.button('Use example').click();
  await expect(answer).toHaveValue('Invoice Studio');
  await ui.button('Back').click();
  await expect(answer).toHaveValue('Team blue');
  await ui.button('Next').click();
  await expect(answer).toHaveValue('Invoice Studio');
  await answer.fill('Shop {{job.project}}\nBuild 3');
  await ui.button('Next').click();
  await expect(ui.dialog.getByText('What is the owner name?')).toBeVisible();
  await expect(answer).toHaveValue('Ada');
  await ui.button('Review').click();
  await expect(ui.dialog.getByRole('heading', { name: 'Review answers' })).toBeFocused();
  await ui.button('Edit Job 1 project').click();
  await expect(answer).toHaveValue('Team blue');
  await answer.fill('Finance');
  await ui.button('Review').click();
  await ui.dialog.getByText('Preview prompts').click();
  await expect(ui.dialog.getByText('Build Shop {{job.project}} Build 3 for Finance')).toBeVisible();
  await expect(ui.dialog.getByText('Approve Shop {{job.project}} Build 3 for Ada')).toBeVisible();
  expect(ui.requests).toHaveLength(0);
  await ui.button('Start run').click();
  await expect.poll(() => ui.requests.length).toBe(1);
  expect(ui.requests[0].definition.parameters).toEqual(guided.parameters);
  expect(ui.requests[0].values).toEqual([
    { name: 'project', value: 'Shop {{job.project}}\nBuild 3' },
    { name: 'project', cardId: 1, value: 'Finance' },
    { name: 'ownerName', cardId: 2, value: 'Ada' },
  ]);
});

// L2-259 AC3, AC5, AC6. Each input can be revisited and incomplete work stays local.
test('jump between questions, read scoped context and dismiss tips before the wizard', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  await ui.open(guided);
  const opener = ui.button(launch);
  await opener.click();
  await ui.dialog.getByText('Where it’s used').click({ timeout: 3000 });
  await expect(ui.dialog.getByText('Build {{project}} for {{job.project}}')).toBeVisible();
  await expect(ui.dialog.getByText('Approve {{project}} for {{job.ownerName}}')).toHaveCount(0);
  await ui.button('All questions').click();
  await ui.button('Review answers').click();
  await expect(ui.button('Start run')).toBeDisabled();
  await expect(ui.dialog.getByText('Answer required')).toBeVisible();
  await ui.button('Edit Workflow project').click();
  const info = ui.button('More information');
  const tip = ui.dialog.getByRole('tooltip');
  await info.hover();
  await expect(tip).toHaveText('Used in the public description.');
  await ui.dialog.getByRole('heading', { name: launch }).hover();
  await expect(tip).not.toBeVisible();
  await info.focus();
  await expect(tip).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(tip).not.toBeVisible();
  await expect(ui.dialog).toBeVisible();
  await ui.text('Your answer').fill('Temporary');
  await ui.button('All questions').click();
  await ui.dialog.getByRole('button', { name: /3\. What is the owner name/ }).click();
  await expect(ui.text('Your answer')).toBeFocused();
  await expect(ui.text('Your answer')).toHaveValue('Ada');
  await page.keyboard.press('Escape');
  await expect(opener).toBeFocused();
  await opener.click();
  await expect(ui.text('Your answer')).toHaveValue('Studio');
  await ui.button('Next').click();
  await expect(ui.text('Your answer')).toHaveValue('');
  await ui.button('Cancel').click();
  await expect(opener).toBeFocused();
  expect(ui.requests).toHaveLength(0);
});

// L2-259 AC2, AC3, AC5. Legacy templates and long inputs use the existing editor and resolver.
test('open the long editor and recover from a prompt that overflows after expansion', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  await ui.open({
    ...workflow,
    cards: [
      { ...workflow.cards[0], prompt: 'Build {{project}} twice {{project}}', parameters: [] },
    ],
  });
  await ui.button(launch).click();
  await expect(ui.dialog.getByText('What is the project?')).toBeVisible();
  const edit = ui.button('Open editor');
  await edit.click({ timeout: 3000 });
  await expect(ui.dialog.locator('.monaco-editor')).toBeVisible();
  await ui.text('Value').focus();
  await page.keyboard.type('One');
  await page.keyboard.press('Enter');
  await page.keyboard.type('Two');
  await expect(ui.dialog.getByText('7 / 65,536')).toBeVisible();
  await ui.button('Apply').click();
  await expect(edit).toBeFocused();
  const answer = ui.text('Your answer');
  await expect(answer).toHaveValue('One\nTwo');
  await edit.click();
  await page
    .getByRole('dialog', { name: 'Edit project' })
    .getByRole('button', { name: 'Cancel' })
    .click();
  await expect(edit).toBeFocused();
  await expect(answer).toHaveValue('One\nTwo');
  await answer.fill('x'.repeat(65536));
  await expect(ui.dialog.getByText('65,536 / 65,536')).toBeVisible();
  await ui.button('Review').click();
  await expect(ui.dialog.getByRole('alert')).toContainText('Job 1 exceeds 65,536');
  await expect(ui.button('Start run')).toBeDisabled();
  await ui.button('Back').click();
  await answer.fill('Revised');
  await ui.button('Review').click();
  await expect(ui.button('Start run')).toBeEnabled();
  await ui.button('Cancel').click();
  await ui.button('Run workflow').click();
  await expect(ui.text('project')).toHaveValue('');
  expect(ui.requests).toHaveLength(0);
});

interface ModelProbe {
  prompts: string[];
  creates: number;
  destroyed: number;
  aborted: number;
  finish?: (value: string) => void;
}
type Browser = Window & { probe: ModelProbe };

async function localModel(page: Page, replies: string[], availability = 'available') {
  await page.addInitScript(
    ({ replies, availability }) => {
      const probe: ModelProbe = { prompts: [], creates: 0, destroyed: 0, aborted: 0 };
      (window as unknown as Browser).probe = probe;
      Object.defineProperty(window, 'LanguageModel', {
        value: {
          availability: async () => availability,
          create: async ({ signal }: { signal: AbortSignal }) => {
            probe.creates++;
            signal.addEventListener('abort', () => probe.aborted++);
            if (availability === 'downloadable') availability = 'available';
            return {
              prompt: async (prompt: string) => {
                probe.prompts.push(prompt);
                const reply = replies.shift();
                if (reply === 'wait')
                  return new Promise<string>((resolve) => (probe.finish = resolve));
                if (reply === 'error') throw Error('Inference failed');
                return reply;
              },
              destroy: () => probe.destroyed++,
            };
          },
        },
      });
    },
    { replies, availability },
  );
}
function probe(page: Page) {
  return page.evaluate(() => {
    const { creates, prompts, destroyed, aborted } = (window as unknown as Browser).probe;
    return { creates, prompts, destroyed, aborted };
  });
}

// L2-259 AC4. Only explicit acceptance inserts an editable value. Each request has local context.
test('explain, answer a follow-up and suggest an editable value on device', async ({ page }) => {
  const ui = new WizardPage(page);
  const remote: string[] = [];
  page.on('request', (request) => {
    const text = request.url() + request.postData();
    if (/private question|Local answer|On-device reply/.test(text)) remote.push(text);
  });
  await localModel(page, [
    'Explain the team name.',
    'On-device reply <b>as text</b>',
    'Local answer',
  ]);
  await ui.open(guided);
  await ui.button(launch).click();
  await expect(ui.dialog.getByText('Ask Gemini Nano')).toBeVisible();
  await expect(ui.button('Explain')).toBeEnabled();
  expect((await probe(page)).creates).toBe(0);
  const answer = ui.text('Your answer');
  await answer.fill('Work in progress');
  await ui.button('Explain').click();
  await expect(ui.dialog.getByText('Explain the team name.')).toBeVisible();
  await expect(answer).toHaveValue('Work in progress');
  const ask = ui.text('Ask a question');
  await expect(ui.button('Ask')).toBeDisabled();
  await ask.fill('A private question about this team?');
  await ask.press('Enter');
  await expect(ui.dialog.getByText('On-device reply <b>as text</b>')).toBeVisible();
  await expect(ui.button('Use suggestion')).toHaveCount(0);
  await ui.button('Next').click();
  await expect(ui.dialog.getByText(/On-device reply/)).toHaveCount(0);
  await expect(ask).toHaveValue('');
  await answer.fill('First draft');
  await ui.button('Suggest answer').click();
  await expect(ui.dialog.getByText('Local answer')).toBeVisible();
  await expect(answer).toHaveValue('First draft');
  await ui.button('Use suggestion').click();
  await expect(answer).toBeFocused();
  await expect(answer).toHaveValue('Local answer');
  await answer.fill('Edited by owner');
  await ui.button('Next').click();
  await expect(ui.button('Explain')).toBeVisible();
  await expect(ui.dialog.getByText('Local answer')).toHaveCount(0);
  const calls = await probe(page);
  expect(calls).toMatchObject({ creates: 3, destroyed: 3, aborted: 0 });
  const [explanation, followUp, suggest] = calls.prompts;
  for (const part of [
    'Invoice export',
    'Job 1',
    'Which team owns this project?',
    'Studio',
    'Work in progress',
    'Build {{project}} for {{job.project}}',
  ])
    expect(explanation).toContain(part);
  expect(explanation).not.toContain('Approve');
  expect(followUp).toContain('A private question about this team?');
  expect(followUp).toContain('Explain the team name.');
  for (const part of [
    'What are you building?',
    'Give your product a name.',
    'Used in the public description.',
    'Invoice Studio',
    'First draft',
  ])
    expect(suggest).toContain(part);
  expect(suggest).not.toContain('private question');
  expect(suggest).not.toContain('Ada');
  expect(remote).toEqual([]);
  expect(ui.requests).toEqual([]);
});

// L2-259 AC4. The owner initiates downloads. Rejected, empty and oversized results are recoverable.
test('download explicitly, retry errors and ignore unusable model output', async ({ page }) => {
  const ui = new WizardPage(page);
  await localModel(page, ['error', '   ', 'x'.repeat(65537), 'Revised'], 'downloadable');
  await ui.open(guided);
  await ui.button(launch).click();
  await expect(ui.button('Download model')).toBeVisible();
  expect((await probe(page)).creates).toBe(0);
  await ui.button('Download model').click();
  await expect(ui.button('Suggest answer')).toBeEnabled();
  expect(await probe(page)).toMatchObject({ creates: 1, prompts: [], destroyed: 1 });
  for (let i = 0; i < 3; i++) {
    await ui.button('Suggest answer').click();
    await expect.poll(async () => (await probe(page)).destroyed).toBe(i + 2);
    await expect(ui.dialog.getByRole('alert')).toContainText('Try again');
    await expect(ui.button('Use suggestion')).toHaveCount(0);
    await expect(ui.text('Your answer')).toHaveValue('Studio');
  }
  await ui.button('Suggest answer').click();
  await expect(ui.dialog.getByText('Revised')).toBeVisible();
  await expect(ui.dialog.getByRole('alert')).toHaveCount(0);
  await expect(ui.text('Your answer')).toHaveValue('Studio');
  expect(ui.requests).toEqual([]);
});

// L2-259 AC4. Simulate a model that resolves after cancellation, even if it ignores AbortSignal.
test('stop, type, navigate, time out or cancel without waiting on local inference', async ({
  page,
}) => {
  await page.clock.install();
  const ui = new WizardPage(page);
  await localModel(page, Array(5).fill('wait'));
  await ui.open(guided);
  await ui.button(launch).click();
  for (const [i, action] of ['Stop', 'Edit', 'Next', 'Timeout', 'Close'].entries()) {
    await ui.button('Suggest answer').click();
    await expect(ui.button('Stop')).toBeEnabled();
    await expect.poll(async () => (await probe(page)).prompts.length).toBe(i + 1);
    if (action === 'Stop') await ui.button('Stop').click();
    if (action === 'Edit') await ui.text('Your answer').fill('Change');
    if (action === 'Next') await ui.button('Next').click();
    if (action === 'Timeout') {
      await page.clock.fastForward(31000);
      await expect(ui.dialog.getByRole('alert')).toContainText('timed out');
    }
    if (action === 'Close') await ui.button('Cancel').click();
    await expect.poll(async () => (await probe(page)).aborted).toBe(i + 1);
    await page.evaluate(() => (window as unknown as Browser).probe.finish?.('Too late'));
    await expect(ui.dialog.getByText('Too late')).toHaveCount(0);
    await expect(ui.button('Use suggestion')).toHaveCount(0);
    if (action !== 'Close')
      await expect(ui.text('Your answer')).toHaveValue(['Studio', 'Change', '', ''][i]);
  }
  expect((await probe(page)).destroyed).toBe(5);
  expect(ui.requests).toEqual([]);
});

test('authored help and manual entry work when the browser has no Prompt API', async ({ page }) => {
  const ui = new WizardPage(page);
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', { value: undefined }),
  );
  await ui.open(guided);
  await ui.button(launch).click();
  await expect(ui.dialog.getByText(/On-device AI is unavailable/)).toBeVisible();
  await ui.button('Next').click();
  await ui.button('Use example').click();
  await expect(ui.text('Your answer')).toHaveValue('Invoice Studio');
  await ui.button('Next').click();
  await ui.button('Review').click();
  await expect(ui.button('Start run')).toBeEnabled();
});

// L2-259 AC1, AC2. The wizard is available while creating a draft, even before the first save.
test('configure a new draft and remove the last parameter to restore direct launch', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  await ui.open(null);
  await ui.text('Workflow title').fill('New work');
  await ui.text('Title').fill('Prepare notes');
  await ui.text('Prompt').fill('Write notes');
  await expect(ui.button(launch)).toHaveCount(0);
  await page.locator('summary').filter({ hasText: 'Workflow parameters' }).click();
  await ui.button('Add parameter').first().click();
  await ui.text('Name').fill('customerURL');
  await ui.button('Configure wizard').click();
  await ui.text('Question').fill('Which customer site should we check?');
  await ui.text('Example').fill('https://example.org');
  await ui.button('Apply').click();
  await ui.button(launch).click();
  await expect(
    ui.dialog.getByRole('heading', { name: 'Which customer site should we check?' }),
  ).toBeVisible();
  await ui.button('Cancel').click();
  await ui.button('Remove customerURL').click();
  await expect(ui.button(launch)).toHaveCount(0);
  await expect(ui.button('Configure wizard')).toHaveCount(0);
  await ui.button('Run workflow').click();
  await expect(ui.button('Use as draft')).toBeVisible();
  expect(ui.requests[0].definition).not.toHaveProperty('parameters');
  expect(ui.requests[0]).not.toHaveProperty('values');
});

// L2-259 AC2, AC5. No values for skipped jobs. An explicitly scheduled workflow starts nothing now.
test('schedule just the steps selected for this run with the wizard', async ({ page }) => {
  const ui = new WizardPage(page);
  const schedules: Submission[] = [];
  await ui.open(guided);
  await page.route('**/api/schedules**', (route) => {
    if (route.request().method() === 'POST') schedules.push(route.request().postDataJSON());
    return route.fulfill({ json: [] });
  });
  await page.getByText(/Steps for this run/).click();
  await page.getByRole('checkbox', { name: '1 · Build' }).uncheck();
  await page.getByRole('switch', { name: 'Schedule for later' }).click();
  await page.getByLabel('Start date').fill('2040-03-05');
  await page.getByLabel('Start time').fill('09:00');
  await expect(ui.button('Schedule workflow')).toBeVisible();
  await ui.button('Schedule workflow with wizard').click();
  await expect(ui.dialog.getByText('Question 1 of 2')).toBeVisible();
  await expect(ui.dialog.getByText('What are you building?')).toBeVisible();
  await ui.dialog.getByText('Where it’s used').click();
  await expect(ui.dialog.getByText(/Build \{\{project/)).toHaveCount(0);
  await ui.text('Your answer').fill('Receipts');
  await ui.button('Next').click();
  await expect(ui.text('Your answer')).toHaveValue('Ada');
  await ui.button('Review').click();
  expect(schedules).toHaveLength(0);
  await ui.dialog.getByRole('button', { name: 'Schedule workflow', exact: true }).click();
  await expect(page).toHaveURL(/\/workflows\?tab=schedules$/);
  expect(ui.requests).toHaveLength(0);
  expect(schedules).toEqual([
    expect.objectContaining({
      startAt: expect.stringMatching(/^2040-03-0/),
      definition: expect.objectContaining({
        cards: [expect.objectContaining({ id: 2, after: [] })],
      }),
      values: [
        { name: 'project', value: 'Receipts' },
        { cardId: 2, name: 'ownerName', value: 'Ada' },
      ],
    }),
  ]);
});

// L2-259 AC1, AC5. Failed retries are safe and the source is available for the next run.
test('lock the review during submission, retry safely and restore original guidance in a copy', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  ui.failures = 2;
  await ui.open(guided);
  await ui.button(launch).click();
  await ui.button('Next').click();
  await ui.text('Your answer').fill('Receipts');
  await ui.button('Next').click();
  await ui.button('Review').click();
  const start = ui.button('Start run');
  await start.click();
  await expect(ui.dialog.getByRole('alert')).toBeFocused();
  await expect(ui.dialog.getByText('Receipts', { exact: true })).toBeVisible();
  let release!: () => void;
  ui.pending = new Promise<void>((resolve) => (release = resolve));
  await start.click();
  await expect(ui.dialog.getByRole('button', { name: 'Starting…' })).toBeDisabled();
  await expect(ui.button('Edit Workflow project')).toBeDisabled();
  await expect(ui.button('Back')).toBeDisabled();
  await expect(ui.button('Cancel')).toBeDisabled();
  await page.keyboard.press('Escape');
  await expect(ui.dialog).toBeVisible();
  release();
  await expect(ui.dialog.getByRole('alert')).toBeFocused();
  expect(ui.requests).toHaveLength(2);
  expect(ui.requests[0]).toEqual(ui.requests[1]);
  await ui.button('Edit Workflow project').click();
  await ui.text('Your answer').fill('Credit notes');
  await ui.button('Review').click();
  await expect(ui.dialog.getByRole('alert')).toHaveCount(0);
  await start.click();
  await ui.button('Use as draft').click();
  expect(ui.requests[2].id).not.toBe(ui.requests[0].id);
  await ui.button(launch).click();
  await expect(ui.dialog.getByText('Which team owns this project?')).toBeVisible();
  await ui.button('Next').click();
  await expect(ui.text('Your answer')).toHaveValue('');
  await expect(ui.dialog.getByText('What are you building?')).toBeVisible();
});

for (const colorScheme of ['light', 'dark'] as const) {
  test.describe('touch in ' + colorScheme, () => {
    test.use({ hasTouch: true, colorScheme, viewport: { width: 320, height: 568 } });
    // L2-259 AC6. Keep long help and actions reachable on a narrow screen in both themes.
    test('configure, tap help, ask and review without horizontal scrolling', async ({ page }) => {
      const ui = new WizardPage(page);
      await localModel(page, ['x'.repeat(1000)]);
      await ui.open({
        ...workflow,
        parameters: [
          {
            name: 'project',
            wizard: {
              question: 'A'.repeat(200),
              hint: 'H'.repeat(500),
              tooltip: 'T'.repeat(500),
              example: 'e'.repeat(1000),
            },
          },
        ],
      });
      const fits = async () => {
        const overflow = await ui.dialog.evaluate((el) =>
          [el, ...el.querySelectorAll<HTMLElement>('*')]
            .filter(
              (e) =>
                e.clientWidth && e.scrollWidth > e.clientWidth + 1 && !e.matches('input,textarea'),
            )
            .map((e) => [e.tagName, e.className, e.scrollWidth - e.clientWidth]),
        );
        expect(overflow).toEqual([]);
        const audit = await new AxeBuilder({ page }).include('[role="dialog"]').analyze();
        expect(
          audit.violations.filter((v) => ['critical', 'serious'].includes(v.impact ?? '')),
        ).toEqual([]);
      };
      await expect(ui.button(launch)).toBeVisible();
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
        320,
      );
      await ui.button('Configure wizard').tap();
      await expect(ui.text('Question')).toBeVisible();
      await fits();
      await ui.button('Cancel').tap();
      await ui.button(launch).tap();
      await expect(ui.button('Next')).toBeInViewport();
      const info = ui.button('More information');
      await info.tap();
      await expect(ui.dialog.getByRole('tooltip')).toHaveText('T'.repeat(500));
      await fits();
      await info.tap();
      await expect(ui.dialog.getByRole('tooltip')).toHaveCount(0);
      await ui.button('Suggest answer').tap();
      await expect(ui.button('Use suggestion')).toBeVisible();
      await fits();
      await ui.button('Use suggestion').tap();
      await expect(ui.text('Your answer')).toHaveValue('x'.repeat(1000));
      await ui.button('All questions').tap();
      await ui.button('Review answers').tap();
      await expect(ui.button('Start run')).toBeInViewport();
      await ui.dialog.getByText('Preview prompts').tap();
      await fits();
      await ui.button('Cancel').tap();
      expect(ui.requests).toEqual([]);
    });
  });
}

// L2-259 AC1, AC3, AC4. Restore the actual draft, including whitespace and a blank answer.
test('author multiline help and undo inserted examples or suggestions until the next edit', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  await localModel(page, ['Candidate', 'Other candidate']);
  await ui.open(guided);
  await ui.button('Configure wizard').click();
  const sample = 'First line\nSecond line';
  await ui.text('Example').fill(sample);
  await expect(ui.text('Example')).toHaveValue(sample);
  await ui.text('Tooltip').fill('Extra\ncontext');
  await ui.button('Apply').click();
  await ui.button(launch).click();
  const answer = ui.text('Your answer');
  await ui.button('Use example').click();
  await expect(answer).toHaveValue(sample);
  await ui.button('Undo').click();
  await expect(answer).toHaveValue('Studio');
  await expect(answer).toBeFocused();
  await answer.fill('  My\nidea');
  await ui.button('Suggest answer').click();
  await ui.button('Use suggestion').click();
  await expect(answer).toHaveValue('Candidate');
  await ui.button('Undo').click();
  await expect(answer).toHaveValue('  My\nidea');
  await ui.button('Next').click();
  await ui.button('Use example').click();
  await ui.button('Undo').click();
  await expect(answer).toHaveValue('');
  await ui.button('Suggest answer').click();
  await ui.button('Use suggestion').click();
  await answer.fill('Keep me');
  await expect(ui.button('Undo')).toHaveCount(0);
  await ui.button('Back').click();
  await expect(ui.button('Undo')).toHaveCount(0);
});

test('keyboard focus follows help, response and menu dismissal without leaving the dialog', async ({
  page,
  browserName,
}) => {
  // WebKit on macOS uses Option-Tab to include buttons in the keyboard sequence.
  const nextControl = browserName === 'webkit' && process.platform === 'darwin' ? 'Alt+Tab' : 'Tab';
  const ui = new WizardPage(page);
  await localModel(page, ['wait', 'Small answer']);
  await ui.open(guided);
  await ui.button(launch).click();
  await ui.button('All questions').click();
  await page.keyboard.press(nextControl);
  await page.keyboard.press('Escape');
  await expect(ui.button('All questions')).toBeFocused();
  await ui.button('Explain').focus();
  await page.keyboard.press('Enter');
  await expect(ui.button('Stop')).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(ui.button('Explain')).toBeFocused();
  await ui.button('Suggest answer').focus();
  await page.keyboard.press('Enter');
  await expect(ui.dialog.getByText('Small answer')).toBeFocused();
  await page.keyboard.press(nextControl);
  await expect(ui.button('Use suggestion')).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(ui.text('Your answer')).toBeFocused();
});

// L2-259 AC2, AC4. Large inputs and unusual but legal token spacing cannot overwhelm local help.
test('bound local context to excerpts, related earlier inputs and the current question', async ({
  page,
}) => {
  const ui = new WizardPage(page);
  await localModel(page, ['One short tip']);
  await ui.open({
    title: 'Project setup',
    parameters: [
      { name: 'owner', defaultValue: 'Example owner' },
      { name: 'unrelated', defaultValue: 'Do not include this' },
      { name: 'customerURL', defaultValue: 'https://example.org/' + 'x'.repeat(40000) },
    ],
    cards: [
      {
        ...workflow.cards[0],
        parameters: [],
        prompt:
          'Unrelated preamble.' +
          'x'.repeat(5000) +
          ' Set up {{ owner }} at {{' +
          ' '.repeat(30000) +
          'customerURL }}.' +
          'y'.repeat(3000) +
          'Unrelated tail.',
      },
    ],
  });
  await ui.button(launch).click();
  await ui.button('Next').click();
  await expect(ui.text('Your answer')).toHaveValue('Do not include this');
  await ui.button('Next').click();
  await expect(ui.text('Your answer')).toHaveValue(/^https:/);
  await ui.button('Explain').click();
  await expect(ui.dialog.getByText('One short tip')).toBeVisible();
  const prompt = (await probe(page)).prompts[0];
  expect(prompt.length).toBeLessThan(3200);
  expect(prompt).toContain('What is the customer URL?');
  expect(prompt).toContain('Example owner');
  expect(prompt).toContain('https://example.org');
  expect(prompt).not.toMatch(/Do not include this|Unrelated preamble|Unrelated tail/);
  await expect(ui.text('Your answer')).toHaveValue('https://example.org/' + 'x'.repeat(40000));
});

test('a short phone screen reveals the whole suggestion action above the footer', async ({
  page,
}) => {
  await page.setViewportSize({ width: 320, height: 568 });
  await localModel(page, ['Invoice Studio']);
  const ui = new WizardPage(page);
  const sample = await readFile('../docs/workflows/software-development.workflow.json', 'utf8');
  await ui.open(JSON.parse(sample).definition);
  await ui.button(launch).click();
  await ui.button('Suggest answer').click();
  await expect(ui.button('Use suggestion')).toBeInViewport({ ratio: 1, timeout: 2000 });
  await ui.button('Use suggestion').click();
  await expect(ui.text('Your answer')).toBeInViewport({ ratio: 1 });
  await expect(ui.button('Undo')).toBeInViewport({ ratio: 1 });
});
