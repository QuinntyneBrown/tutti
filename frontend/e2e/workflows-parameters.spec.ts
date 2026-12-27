// L2-094. Launch-time values stay separate from reusable prompts and defaults.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Locator, type Page } from '@playwright/test';
import { stubApi } from './stub-api';
import type { WorkflowDefinition } from '../projects/tutti/src/app/workflows/workflow';

const button = (root: Page | Locator, name: string) =>
  root.getByRole('button', { name, exact: true });
const field = (root: Page | Locator, name: string) =>
  root.getByRole('textbox', { name, exact: true });
const editor = (page: Page, scope: string) =>
  page
    .locator('details')
    .filter({ has: page.locator('summary', { hasText: scope + ' parameters' }) });
const dialog = (page: Page) => page.getByRole('dialog', { name: 'Run workflow' });

async function add(scope: Locator, name: string, initial?: string) {
  await button(scope, 'Add parameter').click();
  const input = field(scope, 'Name').last();
  await expect(input).toBeFocused();
  await input.fill(name);
  if (initial)
    await scope
      .getByRole('textbox', { name: /Default value/ })
      .last()
      .fill(initial);
}

async function setup(page: Page, template?: WorkflowDefinition) {
  await stubApi(page);
  const requests: {
    id: string;
    definition: WorkflowDefinition;
    values?: unknown[];
    revision?: number;
  }[] = [];
  let failures = 0;
  let pending: Promise<void> | undefined;
  function hold() {
    let resume!: () => void;
    pending = new Promise<void>((resolve) => (resume = resolve));
    return resume;
  }
  await page.route('**/api/workflows**', async (route) => {
    if (route.request().url().endsWith('/artifacts')) return route.fulfill({ json: [] });
    const req = route.request();
    const path = new URL(req.url()).pathname;
    if (req.method() === 'POST') {
      const body = req.postDataJSON();
      requests.push(body);
      await pending;
      if (failures > 0) {
        failures--;
        return route.fulfill({ status: 503 });
      }
      return route.fulfill({ json: body });
    }
    if (path.endsWith('/templates/example'))
      return route.fulfill({ json: { id: 'example', revision: 3, definition: template } });
    const run = requests.at(-1);
    if (run && path.endsWith('/' + run.id)) {
      return route.fulfill({
        json: {
          ...run,
          source: run.definition,
          status: 'Succeeded',
          jobs: run.definition.cards.map((card) => ({
            cardId: card.id,
            jobId: 'job' + card.id,
            status: 'Succeeded',
          })),
        },
      });
    }
    return route.fulfill({ json: [] });
  });
  return { requests, hold, fail: (count = 1) => (failures = count) };
}

test('parameter editors insert into the selected prompt and save only reusable definitions', async ({
  page,
}) => {
  const api = await setup(page);
  await page.goto('/workflows/new');
  const shared = editor(page, 'Workflow');
  const local = editor(page, 'Job');
  await expect(shared.locator('summary')).toBeVisible();
  await expect(button(page, 'Add parameter')).toHaveCount(0);
  await shared.locator('summary').click();
  await add(shared, 'project', 'Invoices');
  await add(shared, 'unused');
  await button(shared, 'Remove unused').click();
  await local.locator('summary').click();
  await add(local, 'file');
  await field(local, 'Name').fill('format');
  const prompt = field(page, 'Prompt');
  await prompt.fill('Build it as ');
  await prompt.evaluate((el: HTMLTextAreaElement) => el.setSelectionRange(6, 8));
  await button(page, 'Insert project').click();
  await expect(prompt).toBeFocused();
  await expect(prompt).toHaveValue('Build {{project}} as ');
  expect(await prompt.evaluate((el: HTMLTextAreaElement) => el.selectionStart)).toBe(17);
  await prompt.evaluate((el: HTMLTextAreaElement) =>
    el.setSelectionRange(el.value.length, el.value.length),
  );
  await button(page, 'Insert job.format').click();
  await expect(prompt).toHaveValue('Build {{project}} as {{job.format}}');
  await button(page, 'Add job').click();
  await expect(button(page, 'Insert job.format')).toHaveCount(0);
  await button(page, 'Insert project').click();
  await expect(prompt).toHaveValue('{{project}}');
  await button(page, 'Save as template').click();
  await expect(page).toHaveURL(/\/workflows\?tab=templates$/);
  expect(api.requests).toHaveLength(1);
  expect(api.requests[0]).toMatchObject({
    revision: 0,
    definition: {
      parameters: [{ name: 'project', defaultValue: 'Invoices' }],
      cards: [
        { parameters: [{ name: 'format' }], prompt: 'Build {{project}} as {{job.format}}' },
        { prompt: '{{project}}' },
      ],
    },
  });
  expect(api.requests[0]).not.toHaveProperty('values');
});

test('parameter validation reveals the name or prompt on the affected job before any request', async ({
  page,
}) => {
  const api = await setup(page);
  await page.goto('/workflows/new');
  await field(page, 'Prompt').fill('Build {{job.format}}');
  const local = editor(page, 'Job');
  await expect(local.locator('summary')).toBeVisible();
  await local.locator('summary').click();
  await add(local, 'format');
  await add(local, 'format');
  await local.locator('summary').click();
  await button(page, 'Add job').click();
  await field(page, 'Prompt').fill('Test {{job.format}}');
  await button(page, 'Save as template').click();
  await expect(field(local, 'Name').last()).toBeFocused();
  await expect(page.getByText('This name is already in use.')).toBeVisible();
  await field(local, 'Name').last().fill('other');
  await button(page, 'Run workflow').click();
  await expect(field(page, 'Prompt')).toBeFocused();
  await expect(field(page, 'Prompt')).toHaveValue('Test {{job.format}}');
  await expect(page.getByText('Unknown parameter “job.format”.')).toBeVisible();
  await expect(dialog(page)).toHaveCount(0);
  expect(api.requests).toEqual([]);
});

const example: WorkflowDefinition = {
  title: 'Exports',
  parameters: [{ name: 'project', defaultValue: 'Invoices' }],
  cards: [
    {
      id: 1,
      x: 40,
      y: 60,
      title: 'Build',
      kind: 'implement',
      prompt: 'Build {{project}} as {{job.format}}',
      parameters: [{ name: 'format', defaultValue: 'PDF' }],
      after: [],
    },
    {
      id: 2,
      x: 348,
      y: 60,
      title: 'Test',
      kind: 'test',
      prompt: 'Test {{project}} as {{job.format}}',
      parameters: [{ name: 'format' }],
      after: [1],
    },
  ],
};
const open = '/workflows/new?template=example';
const group = (root: Locator, name: string) => root.getByRole('group', { name, exact: true });

test('parameter dialog groups defaults, previews prompts and cancels safely with focus restored', async ({
  page,
}) => {
  const api = await setup(page, example);
  await page.goto(open);
  const run = button(page, 'Run workflow');
  await run.click();
  const panel = dialog(page);
  await expect(panel).toBeVisible();
  const project = field(group(panel, 'Workflow'), 'project');
  const format = field(group(panel, 'Job 2'), 'format');
  await expect(project).toBeFocused();
  await expect(project).toHaveValue('Invoices');
  await expect(field(group(panel, 'Job 1'), 'format')).toHaveValue('PDF');
  await expect(format).toHaveValue('');
  await expect(panel.getByRole('textbox')).toHaveCount(3);
  await panel.getByText('Preview prompts').click();
  await expect(panel.getByText('Test Invoices as {{job.format}}')).toBeVisible();
  await format.fill('   ');
  await button(panel, 'Start run').click();
  await expect(format).toBeFocused();
  await expect(panel.getByText('Enter a value for format.')).toBeVisible();
  await project.fill('Sales $1 {{job.format}} <b>');
  await format.fill('CSV');
  await expect(panel.getByText('Build Sales $1 {{job.format}} <b> as PDF')).toBeVisible();
  await expect(panel.getByText('Test Sales $1 {{job.format}} <b> as CSV')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(run).toBeFocused();
  await run.press('Enter');
  await expect(project).toHaveValue('Invoices');
  await expect(format).toHaveValue('');
  await button(panel, 'Cancel').click();
  await expect(run).toBeFocused();
  await expect(field(page, 'Prompt')).toHaveValue(example.cards[0].prompt);
  expect(api.requests).toEqual([]);
  await button(page, 'Update template').click();
  await expect(page).toHaveURL(/\/workflows\?tab=templates$/);
  expect(api.requests).toHaveLength(1);
  expect(api.requests[0]).toMatchObject({
    id: 'example',
    revision: 3,
    definition: { parameters: example.parameters },
  });
  expect(api.requests[0]).not.toHaveProperty('values');
});

test('parameterized launch uses resolved prompts for automatic metadata and safe retries', async ({
  page,
}) => {
  const api = await setup(page, example);
  await page.addInitScript(() => {
    Object.defineProperty(window, 'LanguageModel', {
      value: {
        availability: async () => 'available',
        create: async () => ({
          prompt: async (value: string) => {
            const calls = JSON.parse(sessionStorage.getItem('calls') ?? '[]');
            sessionStorage.setItem('calls', JSON.stringify([...calls, JSON.parse(value)]));
            return JSON.stringify({
              title: 'Tickets',
              jobs: [
                { title: 'Build exports', kind: 'implement' },
                { title: 'Check exports', kind: 'review' },
              ],
            });
          },
          destroy() {},
        }),
      },
    });
  });
  api.fail(2);
  await page.goto(open);
  await button(page, 'Run workflow').click();
  const panel = dialog(page);
  await expect(panel).toBeVisible();
  const project = field(panel, 'project');
  const format = field(group(panel, 'Job 2'), 'format');
  const start = button(panel, 'Start run');
  await project.fill('Receipts');
  await format.fill('CSV');
  await start.click();
  await expect(panel.getByRole('alert')).toHaveText('Couldn’t start the workflow. Try again.');
  await expect(format).toHaveValue('CSV');
  const resume = api.hold();
  await start.click();
  await expect(button(panel, 'Starting…')).toBeDisabled();
  await expect(project).toHaveAttribute('readonly', '');
  await expect(button(panel, 'Cancel')).toBeDisabled();
  await expect(panel.getByRole('alert')).toHaveCount(0);
  await page.keyboard.press('Escape');
  await expect(panel).toBeVisible();
  resume();
  await expect(panel.getByRole('alert')).toBeFocused();
  expect(api.requests).toHaveLength(2);
  expect(api.requests[0]).toEqual(api.requests[1]);
  await project.fill('Tickets');
  await expect(panel.getByRole('alert')).toHaveCount(0);
  await start.click();
  await expect(button(page, 'Use as draft')).toBeVisible();
  const body = api.requests[2];
  expect(body.id).not.toBe(api.requests[0].id);
  expect(body.values).toEqual([
    { name: 'project', value: 'Tickets' },
    { cardId: 1, name: 'format', value: 'PDF' },
    { cardId: 2, name: 'format', value: 'CSV' },
  ]);
  expect(body.definition).toMatchObject({
    title: 'Tickets',
    parameters: example.parameters,
    cards: [
      { prompt: example.cards[0].prompt, title: 'Build exports' },
      { kind: 'review', after: [1], prompt: example.cards[1].prompt },
    ],
  });
  expect(await page.evaluate(() => JSON.parse(sessionStorage.getItem('calls') ?? '[]'))).toEqual([
    ['Build Receipts as PDF', 'Test Receipts as CSV'],
    ['Build Tickets as PDF', 'Test Tickets as CSV'],
  ]);
});

test('parameters local to a loop work alone with manual metadata and a task generator', async ({
  page,
}) => {
  const card = {
    ...example.cards[0],
    generation: 'review' as const,
    prompt: 'Plan {{job.format}} tests',
    loop: { interval: 'every hour', seconds: 3600, scope: 'branch' as const },
  };
  const api = await setup(page, { title: 'Plan', cards: [card] });
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  await page.goto(open);
  await button(page, 'Run workflow').click();
  const panel = dialog(page);
  await expect(panel).toBeVisible();
  await expect(group(panel, 'Workflow')).toHaveCount(0);
  await expect(panel.getByRole('textbox')).toHaveCount(1);
  await expect(field(group(panel, 'Job 1'), 'format')).toHaveValue('PDF');
  await button(panel, 'Start run').click();
  await expect(button(page, 'Use as draft')).toBeVisible();
  expect(api.requests[0]).toMatchObject({
    definition: { title: 'Plan', cards: [card] },
    values: [{ cardId: 1, name: 'format', value: 'PDF' }],
  });
});

test('zero parameters preserves a literal prompt and starts in one click', async ({ page }) => {
  const api = await setup(page);
  await page.goto('/workflows/new');
  await field(page, 'Prompt').fill('Explain {{ example }}');
  await button(page, 'Run workflow').click();
  await expect(button(page, 'Use as draft')).toBeVisible();
  expect(api.requests).toHaveLength(1);
  expect(api.requests[0]).not.toHaveProperty('values');
  expect(api.requests[0].definition.cards[0].prompt).toBe('Explain {{ example }}');
});

for (const colorScheme of ['light', 'dark'] as const) {
  test('parameter dialog scrolls on touch phones in ' + colorScheme, async ({ browser }) => {
    const context = await browser.newContext({
      colorScheme,
      hasTouch: true,
      viewport: { width: 320, height: 568 },
    });
    try {
      const page = await context.newPage();
      const api = await setup(page, {
        ...example,
        parameters: [
          ...example.parameters!,
          ...Array.from({ length: 8 }, (_, i) => ({ name: 'key' + i + 'x'.repeat(60) })),
        ],
      });
      await page.goto(open);
      await editor(page, 'Workflow').locator('summary').tap({ timeout: 4000 });
      await editor(page, 'Job').locator('summary').tap();
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
        320,
      );
      await button(page, 'Run workflow').tap();
      const panel = dialog(page);
      await expect(panel).toBeVisible();
      await panel.getByText('Preview prompts').tap();
      await expect(button(panel, 'Start run')).toBeInViewport();
      expect(await panel.evaluate((el) => el.scrollWidth)).toBeLessThanOrEqual(320);
      const axe = await new AxeBuilder({ page }).include('[role="dialog"]').analyze();
      expect(
        axe.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical'),
      ).toEqual([]);
      await button(panel, 'Cancel').tap();
      await expect(panel).toHaveCount(0);
      expect(api.requests).toHaveLength(0);
    } finally {
      await context.close();
    }
  });
}

test('parameter renames keep matching references in sync across jobs without crossing scopes', async ({
  page,
}) => {
  const api = await setup(page, example);
  await page.goto(open);
  const shared = editor(page, 'Workflow');
  const local = editor(page, 'Job');
  await shared.locator('summary').click();
  await field(shared, 'Name').fill('format');
  await field(shared, 'Name').press('Tab');
  const prompt = field(page, 'Prompt');
  await expect(prompt).toHaveValue('Build {{format}} as {{job.format}}');
  await local.locator('summary').click();
  await field(local, 'Name').fill('file');
  await button(page, 'Update template').click();
  await expect(page).toHaveURL(/\/workflows\?tab=templates$/);
  expect(api.requests[0].definition).toMatchObject({
    parameters: [{ name: 'format', defaultValue: 'Invoices' }],
    cards: [
      {
        parameters: [{ name: 'file', defaultValue: 'PDF' }],
        prompt: 'Build {{format}} as {{job.file}}',
      },
      { parameters: [{ name: 'format' }], prompt: 'Test {{format}} as {{job.format}}' },
    ],
  });
});

test('parameterized run shows actual prompts and Use as draft restores reusable placeholders', async ({
  page,
}) => {
  await setup(page);
  await page.route('**/api/workflows/previous', (route) =>
    route.fulfill({
      json: {
        id: 'previous',
        status: 'Succeeded',
        source: example,
        definition: {
          title: 'Tickets',
          cards: example.cards.map(({ parameters, ...card }, i) => ({
            ...card,
            prompt: i ? 'Test Tickets as CSV' : 'Build Tickets as PDF',
          })),
        },
        jobs: example.cards.map((card) => ({
          cardId: card.id,
          jobId: 'previous' + card.id,
          status: 'Succeeded',
        })),
      },
    }),
  );
  await page.goto('/workflows/previous');
  await expect(field(page, 'Prompt')).toHaveValue('Build Tickets as PDF');
  await expect(editor(page, 'Workflow')).toHaveCount(0);
  await expect(editor(page, 'Job')).toHaveCount(0);
  await button(page, 'Use as draft').click();
  await expect(field(page, 'Prompt')).toHaveValue(example.cards[0].prompt);
  await button(page, 'Run workflow').click();
  const panel = dialog(page);
  await expect(field(panel, 'project')).toHaveValue('Invoices');
  await expect(field(group(panel, 'Job 2'), 'format')).toHaveValue('');
  await button(panel, 'Close').click();
  await expect(button(page, 'Run workflow')).toBeFocused();
});

test('an oversized parameter expansion can be corrected before any work starts', async ({
  page,
}) => {
  const api = await setup(page, {
    title: 'Export',
    parameters: [{ name: 'project', defaultValue: 'x'.repeat(32769) }],
    cards: [{ ...example.cards[0], parameters: [], prompt: '{{project}}{{project}}' }],
  });
  await page.goto(open);
  await button(page, 'Run workflow').click();
  const panel = dialog(page);
  await button(panel, 'Start run').click();
  await expect(panel.getByRole('alert')).toContainText('Job 1 exceeds 65,536 characters');
  await expect(panel.getByRole('alert')).toBeFocused();
  expect(api.requests).toHaveLength(0);
  const value = field(panel, 'project');
  await value.fill('Sales');
  await expect(panel.getByRole('alert')).toHaveCount(0);
  await value.press('Enter');
  await expect(button(page, 'Use as draft')).toBeVisible();
  expect(api.requests).toHaveLength(1);
  expect(api.requests[0].values).toEqual([{ name: 'project', value: 'Sales' }]);
});

// L2-095 AC1–3. Exercise real Monaco and isolate only the device model.
test('draft a multiline brief, edit in Monaco and apply only to this run', async ({ page }) => {
  const api = await setup(page, example);
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', {
      value: {
        availability: async () => 'available',
        create: async () => ({
          prompt: async (text: string) => {
            sessionStorage.setItem('instruction', text);
            return '# Store\nGuest checkout';
          },
          destroy() {
            sessionStorage.setItem('released', 'yes');
          },
        }),
      },
    }),
  );
  await page.goto(open);
  await button(page, 'Run workflow').click();
  await field(group(dialog(page), 'Job 2'), 'format').fill('CSV');
  await button(page, 'Open editor for project').click({ timeout: 3000 });
  const panel = page.getByRole('dialog', { name: 'Edit project' });
  await expect(panel.locator('.monaco-editor')).toBeVisible();
  const instruction = 'Draft a product brief for an online store';
  await field(panel, 'Ask Gemini Nano').fill(instruction);
  await button(panel, 'Draft').click();
  await expect(panel.getByText('22 / 65,536')).toBeVisible();
  expect(
    await page.evaluate(() => [
      sessionStorage.getItem('instruction'),
      sessionStorage.getItem('released'),
    ]),
  ).toEqual([instruction, 'yes']);
  await field(panel, 'Value').focus();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('End');
  await page.keyboard.press('Enter');
  await page.keyboard.insertText('No account required.');
  await button(panel, 'Apply').click();
  const brief = '# Store\nGuest checkout\nNo account required.';
  await expect(field(dialog(page), 'project')).toHaveValue(brief);
  await dialog(page).getByText('Preview prompts').click();
  await expect(dialog(page).locator('.workflow-values__job p').first()).toHaveText(
    'Build ' + brief + ' as PDF',
  );
  expect(api.requests).toHaveLength(0);
  await button(page, 'Start run').click();
  await expect.poll(() => api.requests.length).toBe(1);
  expect(api.requests[0].values).toContainEqual({ name: 'project', value: brief });
  expect(api.requests[0].definition.parameters).toEqual(example.parameters);
});

test('manual Monaco editing on a phone preserves local scope, focus and cancellation', async ({
  page,
}) => {
  await setup(page, example);
  await page.setViewportSize({ width: 320, height: 640 });
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', { value: undefined }),
  );
  await page.goto(open);
  await button(page, 'Run workflow').click();
  const first = group(dialog(page), 'Job 1');
  const second = group(dialog(page), 'Job 2');
  const launch = button(second, 'Open editor for format');
  await launch.click({ timeout: 3000 });
  const panel = page.getByRole('dialog', { name: 'Edit format' });
  await expect(panel.getByText(/Gemini Nano is unavailable/)).toBeVisible();
  await expect(button(panel, 'Apply')).toBeDisabled();
  await expect(panel.locator('.monaco-editor')).toBeVisible();
  expect(await panel.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);
  await field(panel, 'Value').focus();
  await page.keyboard.insertText('Discard');
  await page.keyboard.press('Escape');
  await expect(launch).toBeFocused();
  await expect(field(second, 'format')).toHaveValue('');
  await launch.click();
  await field(panel, 'Value').focus();
  await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
  await page.evaluate(() => navigator.clipboard.writeText('Product details\n'.repeat(4096) + 'x'));
  await page.keyboard.press('ControlOrMeta+v');
  await expect(button(panel, 'Apply')).toBeDisabled();
  await expect(panel.getByText('65,537 / 65,536')).toBeVisible();
  await page.keyboard.press('Backspace');
  await expect(panel.getByText('65,536 / 65,536')).toBeVisible();
  await button(panel, 'Apply').click();
  await expect(field(first, 'format')).toHaveValue('PDF');
  await expect(field(second, 'format')).toHaveValue('Product details\n'.repeat(4096));
});

test('Gemini Nano download, stop and failure leave a manually entered value intact', async ({
  page,
}) => {
  const api = await setup(page, example);
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', {
      value: {
        availability: async () => 'downloadable',
        create: async () => ({
          prompt: async (_: string, { signal }: { signal: AbortSignal }) => {
            if (sessionStorage.getItem('released')) throw new Error('model failed');
            return new Promise<string>((resolve) =>
              signal.addEventListener('abort', () => resolve('obsolete')),
            );
          },
          destroy() {
            sessionStorage.setItem('released', 'yes');
          },
        }),
      },
    }),
  );
  await page.goto(open);
  await button(page, 'Run workflow').click();
  await button(page, 'Open editor for project').click();
  const panel = page.getByRole('dialog', { name: 'Edit project' });
  await field(panel, 'Ask Gemini Nano').fill('Describe an online shop');
  await button(panel, 'Download and draft').click();
  await expect(button(panel, 'Apply')).toBeDisabled();
  await button(panel, 'Stop').click();
  await button(panel, 'Download and draft').click();
  await expect(panel.getByText('Couldn’t draft. Try again.')).toBeVisible();
  await button(panel, 'Apply').click();
  await expect(field(dialog(page), 'project')).toHaveValue('Invoices');
  expect(api.requests).toHaveLength(0);
});

test('Monaco positions multiple lines under the installed style policy', async ({ page }) => {
  await setup(page, example);
  await page.route('**/workflows/new?template=example', async (route) => {
    const response = await route.fetch();
    await route.fulfill({
      response,
      headers: { ...response.headers(), 'content-security-policy': "style-src-attr 'none'" },
    });
  });
  await page.goto(open);
  await button(page, 'Run workflow').click();
  await button(group(dialog(page), 'Job 2'), 'Open editor for format').click();
  const panel = page.getByRole('dialog', { name: 'Edit format' });
  await field(panel, 'Value').focus();
  await page.keyboard.type('Online shop');
  await page.keyboard.press('Enter');
  await page.keyboard.type('Checkout');
  const lines = panel.locator('.view-line');
  await expect(lines).toHaveCount(2);
  await expect
    .poll(() =>
      lines.evaluateAll(([a, b]) => b.getBoundingClientRect().top - a.getBoundingClientRect().top),
    )
    .toBeGreaterThan(10);
});

// L2-254 AC1–3
test('template steps skip local inputs and reconnect retained jobs only for this run', async ({
  page,
}) => {
  const definition = {
    title: 'Release',
    cards: [1, 2, 3, 4].map((id) => ({
      id,
      x: id * 250,
      y: 60,
      kind: 'custom',
      title: 'Stage ' + id,
      prompt: 'Do stage ' + id,
      after: id === 4 ? [1, 3] : id === 1 ? [] : [id - 1],
      parameters: id === 2 ? [{ name: 'required' }] : [],
    })),
  };
  const api = await setup(page, definition);
  await page.goto(open);
  const steps = page.locator('details').filter({ hasText: 'Steps for this run' });
  await expect(steps.locator('summary')).toContainText('4/4');
  await steps.locator('summary').click();
  const boxes = steps.getByRole('checkbox');
  for (const box of await boxes.all()) await box.uncheck();
  await expect(button(page, 'Run workflow')).toBeDisabled();
  await boxes.first().check();
  await boxes.last().check();
  await button(page, 'Run workflow').click();
  await expect.poll(() => api.requests.length).toBe(1);
  expect(api.requests[0].definition.cards).toMatchObject([
    { id: 1, after: [] },
    { id: 4, after: [1] },
  ]);
  await page.goto(open);
  await expect(steps.locator('summary')).toContainText('4/4');
  await steps.locator('summary').click();
  await boxes.nth(1).uncheck();
  await button(page, 'Update template').click();
  await expect.poll(() => api.requests.length).toBe(2);
  expect(api.requests[1].definition.cards.map((c) => c.after)).toEqual([[], [1], [2], [1, 3]]);
});
