// L2-098. Check browser file handling against the same owner routes as the node acceptance tests.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page, type Route } from '@playwright/test';
import { readFile } from 'node:fs/promises';
import type { WorkflowDefinition } from '../projects/tutti/src/app/workflows/workflow';
import { stubApi } from './stub-api';

const definition: WorkflowDefinition = {
  title: 'Invoice export',
  parameters: [{ name: 'project', defaultValue: 'Reports' }],
  cards: [
    {
      id: 1,
      x: 50,
      y: 60,
      title: 'Build invoices',
      kind: 'implement',
      prompt: 'Build {{project}}',
      after: [],
      repository: { url: 'https://example.org/app', ref: 'release' },
      pushBranch: true,
    },
    {
      id: 2,
      x: 355,
      y: 60,
      title: 'Verify',
      kind: 'test',
      prompt: 'Test {{project}} in {{job.format}}',
      after: [1],
      parameters: [{ name: 'format' }],
      loop: { interval: 'every minute', seconds: 60, scope: 'prompt' },
      generation: 'review',
      pushBranch: false,
    },
  ],
};
const file = (source: WorkflowDefinition) => ({
  format: 'tutti.workflow',
  version: 1,
  definition: source,
});
const filename = 'invoice-export.workflow.json';
const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const field = (page: Page, name: string) => page.getByRole('textbox', { name, exact: true });
const base = '**/api/workflows';
function attachment(route: Route, draft = definition) {
  return route.fulfill({
    contentType: 'application/json',
    headers: { 'Content-Disposition': 'attachment; filename=' + filename },
    body: JSON.stringify(file(draft), null, 2),
  });
}
async function setup(page: Page, empty = false) {
  await stubApi(page);
  const writes: { id: string; definition: WorkflowDefinition; revision?: number }[] = [];
  await page.route(base + '**', async (route) => {
    const req = route.request();
    const path = new URL(req.url()).pathname.slice('/api/workflows'.length);
    if (req.method() !== 'GET') {
      const body = req.postDataJSON();
      writes.push(body);
      return route.fulfill({ json: body });
    }
    if (path === '/templates')
      return route.fulfill({
        json: empty ? [] : [{ id: 'example', title: definition.title, count: 2, revision: 5 }],
      });
    if (path === '/templates/example')
      return route.fulfill({ json: { id: 'example', definition, revision: 5 } });
    if (path === '/repeat')
      return route.fulfill({
        json: {
          id: 'repeat',
          status: 'Succeeded',
          createdAt: new Date().toISOString(),
          definition: {
            ...definition,
            cards: [{ ...definition.cards[1], after: [], prompt: 'Launch-specific value' }],
          },
          jobs: [{ cardId: 2, jobId: 'j1', status: 'Succeeded' }],
        },
      });
    return route.fulfill({ json: [] });
  });
  return writes;
}

/** Opens the menu of the template and focuses Download. */
async function templateMenu(page: Page, title = 'Invoice export') {
  await button(page, 'More actions for ' + title).press('Enter');
  await expect(page.getByRole('menuitem', { name: 'Download' })).toBeFocused();
}
async function download(page: Page, name: string, template = false) {
  const control = button(page, name);
  if (template) await templateMenu(page);
  else await control.focus();
  const pending = page.waitForEvent('download', { timeout: 5000 });
  await page.keyboard.press('Enter');
  const result = await pending;
  expect(result.suggestedFilename()).toEqual(filename);
  const json = JSON.parse(await readFile(await result.path(), 'utf8'));
  await expect(control).toBeFocused();
  return json;
}

// L2-098 AC1, AC2, AC5
test('keyboard downloads a template and the original workflow behind a run without saving', async ({
  page,
}) => {
  const writes = await setup(page);
  await page.route(base + '/templates/example/download', (r) => attachment(r));
  await page.route(base + '/repeat/download', (r) => attachment(r));
  await page.goto('/workflows?tab=templates');
  const label = 'More actions for Invoice export';
  expect(await download(page, label, true)).toEqual(file(definition));
  await expect(page).toHaveURL(/\/workflows\?tab=templates$/);
  await page.goto('/workflows/repeat');
  await expect(field(page, 'Prompt')).toHaveValue('Launch-specific value');
  expect(await download(page, 'Download workflow')).toEqual(file(definition));
  await expect(page).toHaveURL(/\/workflows\/repeat$/);
  expect(writes).toEqual([]);
});

// L2-098 AC1, AC5
test('a template download can fail and retry without navigating or deleting the template', async ({
  page,
}) => {
  const writes = await setup(page);
  let fail = true;
  let resume!: () => void;
  const wait = new Promise<void>((resolve) => (resume = resolve));
  await page.route(base + '/templates/example/download', async (r) => {
    if (!fail) return attachment(r);
    await wait;
    return r.fulfill({ status: 503 });
  });
  await page.goto('/workflows?tab=templates');
  const name = 'More actions for Invoice export';
  await templateMenu(page);
  await page.keyboard.press('Enter');
  await expect(page.getByRole('row', { name: /Invoice export/ })).toContainText('Downloading…');
  fail = false;
  resume();
  await expect(page.getByRole('alert')).toContainText('Couldn’t download the workflow');
  expect(await download(page, name, true)).toEqual(file(definition));
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(page.getByRole('row', { name: /Invoice export/ })).toBeVisible();
  expect(writes).toEqual([]);
});

const sourceFile = {
  name: filename,
  mimeType: 'application/json',
  buffer: Buffer.from(JSON.stringify(file(definition), null, 2)),
};
async function upload(page: Page, input = sourceFile) {
  if (!(await page.getByRole('dialog').isVisible())) await button(page, 'New workflow').click();
  const action = button(page, 'Upload workflow');
  await expect(action).toBeVisible();
  const chooser = page.waitForEvent('filechooser');
  await action.press('Enter');
  await (await chooser).setFiles(input);
}

// L2-098 AC3. Automatic metadata is enabled. Its model should never receive file contents.
test('upload opens a private editable draft and saving creates a separate template', async ({
  page,
}) => {
  const writes = await setup(page);
  await page.addInitScript(() => {
    Object.defineProperty(window, 'LanguageModel', {
      value: {
        availability: async () => 'available',
        create: async () => {
          localStorage.setItem('model-invoked', 'true');
          throw new Error('Unexpected prompt');
        },
      },
    });
  });
  let uploads = 0;
  await page.route(base + '/upload', (route) => {
    expect(route.request().method()).toBe('POST');
    expect(route.request().postDataBuffer()).toEqual(sourceFile.buffer);
    uploads++;
    return route.fulfill({ json: definition });
  });
  await page.goto('/workflows');
  await upload(page);
  await expect(page).toHaveURL(/\/workflows\/new$/);
  await expect(page.getByText('Uploaded draft')).toBeVisible();
  await expect(page.getByText(/Review prompts, repositories/)).toBeVisible();
  await expect(field(page, 'Workflow title')).toHaveValue(definition.title);
  await expect(field(page, 'Title')).toHaveValue('Build invoices');
  await expect(page.getByRole('combobox', { name: 'Kind' })).toHaveValue('implement');
  await expect(field(page, 'Prompt')).toHaveValue('Build {{project}}');
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
  await expect(button(page, 'Update template')).toHaveCount(0);
  expect(
    await page.evaluate(() => JSON.stringify([history.state, sessionStorage, localStorage])),
  ).not.toContain('Build invoices');
  expect(writes).toEqual([]);
  await button(page, 'Run workflow').click();
  await expect(page.getByRole('dialog', { name: 'Run workflow' })).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  expect(writes).toEqual([]);
  await field(page, 'Prompt').fill('Updated {{project}}');
  await button(page, 'Save as template').click();
  await expect(page).toHaveURL(/\/workflows\?tab=templates$/);
  expect(uploads).toBe(1);
  expect(writes).toHaveLength(1);
  expect(writes[0].id).not.toBe('example');
  expect(writes[0].revision).toBe(0);
  expect(writes[0].definition).toEqual({
    ...definition,
    cards: [{ ...definition.cards[0], prompt: 'Updated {{project}}' }, definition.cards[1]],
  });
  expect(await page.evaluate(() => localStorage.getItem('model-invoked'))).toBeNull();
});

// L2-098 AC3–5
test('empty list allows upload, reports invalid files and retries the same file without side effects', async ({
  page,
}) => {
  const writes = await setup(page, true);
  let requests = 0;
  let resume!: () => void;
  const waiting = new Promise<void>((resolve) => (resume = resolve));
  await page.route(base + '/upload', async (route) => {
    requests++;
    if (requests === 1) {
      await waiting;
      return route.fulfill({ status: 400, json: { title: 'The connections form a cycle.' } });
    }
    return route.fulfill({ json: definition });
  });
  await page.goto('/workflows');
  await expect(page.getByText('Nothing is running.')).toBeVisible();
  await upload(page, { ...sourceFile, name: 'wrong.txt' });
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText('JSON file');
  await upload(page, { ...sourceFile, buffer: Buffer.alloc(1024 * 1024 + 1) });
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText('1 MiB');
  expect(requests).toBe(0);
  await upload(page);
  await expect(button(page, 'Checking file…')).toBeDisabled();
  resume();
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText('The connections form a cycle.');
  await expect(button(page, 'Upload workflow')).toBeFocused();
  await upload(page);
  await expect(page.getByText('Uploaded draft')).toBeVisible();
  expect(requests).toBe(2);
  await page.goBack();
  await expect(page).toHaveURL(/\/workflows$/);
  expect(writes).toEqual([]);
});

// L2-098 AC1, AC3, AC5
test('download includes draft edits and parameters without opening the launch dialog or saving', async ({
  page,
}) => {
  const writes = await setup(page);
  await page.route(base + '/upload', (r) => r.fulfill({ json: definition }));
  let requests = 0;
  await page.route(base + '/download', (r) => {
    requests++;
    expect(r.request().method()).toBe('POST');
    if (requests === 1) return r.fulfill({ status: 503 });
    return attachment(r, r.request().postDataJSON());
  });
  await page.goto('/workflows');
  await upload(page);
  const action = button(page, 'Download workflow');
  await expect(action).toBeVisible();
  await field(page, 'Title').fill('New invoice job');
  await field(page, 'Prompt').fill('Updated {{project}}');
  await action.click();
  await expect(page.getByRole('alert')).toContainText('Couldn’t download the workflow.');
  await expect(field(page, 'Prompt')).toHaveValue('Updated {{project}}');
  expect(await download(page, 'Download workflow')).toEqual(
    file({
      ...definition,
      cards: [
        { ...definition.cards[0], title: 'New invoice job', prompt: 'Updated {{project}}' },
        definition.cards[1],
      ],
    }),
  );
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await expect(page).toHaveURL(/\/workflows\/new$/);
  await field(page, 'Prompt').fill('');
  await action.click();
  await expect(field(page, 'Prompt')).toBeFocused();
  expect(requests).toBe(2);
  expect(writes).toEqual([]);
});

// L2-098 AC1
test('fresh drafts resolve metadata while downloads of reopened templates keep their original names', async ({
  page,
}) => {
  const writes = await setup(page);
  await page.route(base + '/download', (r) => attachment(r, r.request().postDataJSON()));
  await page.goto('/workflows/new?template=example');
  await expect(button(page, 'Download workflow')).toBeVisible();
  expect(await download(page, 'Download workflow')).toEqual(file(definition));
  await page.goto('/workflows/new');
  await field(page, 'Prompt').fill('Review invoice records');
  const result = await download(page, 'Download workflow');
  expect(result.definition.title).toBe('Review invoice records');
  expect(result.definition.cards[0]).toMatchObject({
    prompt: 'Review invoice records',
    kind: 'review',
    title: 'Review invoice records',
  });
  expect(writes).toEqual([]);
});

for (const theme of ['light', 'dark'] as const) {
  // L2-098 AC5
  test(
    'workflow file controls fit touch screens and pass accessibility checks in ' + theme,
    async ({ browser }) => {
      const context = await browser.newContext({
        colorScheme: theme,
        hasTouch: true,
        viewport: { width: 320, height: 800 },
      });
      const page = await context.newPage();
      try {
        const writes = await setup(page);
        await page.route(base + '/upload', (r) => r.fulfill({ json: definition }));
        await page.goto('/workflows?tab=templates');
        const layouts = async () => {
          for (const width of [320, 390, 768, 1280]) {
            await page.setViewportSize({ width, height: 850 });
            expect(
              await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth),
            ).toBe(true);
            for (const control of await page
              .locator('.workflow__actions button,.workflows__actions button,.table__end button')
              .all()) {
              const rect = await control.boundingBox();
              expect(rect!.x).toBeGreaterThanOrEqual(0);
              expect(rect!.x + rect!.width).toBeLessThanOrEqual(width + 1);
            }
          }
          const results = await new AxeBuilder({ page })
            .include('.workflow__head,.workflows__head,.table-wrap,.workflow__review')
            .analyze();
          expect(results.violations).toEqual([]);
        };
        await expect(button(page, 'More actions for Invoice export')).toBeVisible();
        await layouts();
        await page.setViewportSize({ width: 320, height: 800 });
        await button(page, 'New workflow').tap();
        const chooser = page.waitForEvent('filechooser');
        await button(page, 'Upload workflow').tap();
        await (await chooser).setFiles(sourceFile);
        await expect(button(page, 'Download workflow')).toBeVisible();
        await layouts();
        expect(writes).toEqual([]);
      } finally {
        await context.close();
      }
    },
  );
}

// L2-098 AC5, AC6. The real template titles and initial card positions exercise the compact layout.
test('Software Development fits on two lines beside the template actions at 320 px', async ({
  page,
}) => {
  await setup(page);
  await page.setViewportSize({ width: 320, height: 800 });
  await page.route(base + '/templates', (r) =>
    r.fulfill({
      json: [{ id: 'software', title: 'Software Development', count: 12, revision: 1 }],
    }),
  );
  await page.goto('/workflows?tab=templates');
  const name = page.getByText('Software Development', { exact: true });
  await expect(name).toBeVisible();
  expect(
    await name.evaluate((el) => {
      const range = document.createRange();
      range.selectNodeContents(el);
      return range.getClientRects().length;
    }),
  ).toBeLessThanOrEqual(2);
  await expect(button(page, 'More actions for Software Development')).toBeVisible();
});

test('resizing the Family Day Planning draft keeps the selected card inside the canvas', async ({
  page,
}) => {
  await setup(page);
  const buffer = await readFile('../docs/workflows/family-day-planning.workflow.json');
  const source = JSON.parse(buffer.toString('utf8'));
  await page.route(base + '/upload', (r) => r.fulfill({ json: source.definition }));
  await page.setViewportSize({ width: 1360, height: 905 });
  await page.goto('/workflows');
  await upload(page, { ...sourceFile, buffer });
  const selected = page.locator('.workflow-card--selected');
  await expect(selected).toBeVisible();
  await page.setViewportSize({ width: 320, height: 905 });
  await expect
    .poll(
      () =>
        selected.evaluate((card) => {
          const bounds = card.getBoundingClientRect();
          const canvas = card.closest('app-workflow-canvas')!.getBoundingClientRect();
          return (
            bounds.top >= canvas.top &&
            bounds.bottom <= canvas.bottom &&
            bounds.left >= canvas.left &&
            bounds.right <= canvas.right
          );
        }),
      { timeout: 2000 },
    )
    .toBe(true);
  await expect(selected).toHaveCSS('top', source.definition.cards[0].y + 'px');
});
