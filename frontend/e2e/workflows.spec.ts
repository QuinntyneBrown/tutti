// L2-090 AC1–6. Use the actual editor with an isolated owner API and browser model.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';
import type { WorkflowDefinition, WorkflowRun } from '../projects/tutti/src/app/workflows/workflow';

async function setup(page: Page) {
  await stubApi(page);
  const requests: { id: string; definition: WorkflowDefinition }[] = [];
  let run: WorkflowRun | undefined;
  await page.route('**/api/workflows**', (route) => {
    if (route.request().url().endsWith('/artifacts')) return route.fulfill({ json: [] });
    const req = route.request();
    if (req.method() === 'POST') {
      const body = req.postDataJSON();
      requests.push(body);
      run = {
        ...body,
        createdAt: new Date().toISOString(),
        status: 'Running',
        jobs: body.definition.cards.map((c: { id: number }, i: number) => ({
          cardId: c.id,
          jobId: 'a' + i,
          status: i ? 'Blocked' : 'Running',
        })),
      };
      return route.fulfill({ status: 202, json: run });
    }
    return route.fulfill({
      json: /\/workflows(\/(templates|loops))?$/.test(req.url()) ? [] : (run ?? {}),
    });
  });
  return requests;
}

const button = (p: Page, name: string) => p.getByRole('button', { name, exact: true });
const prompt = (p: Page) => p.getByRole('textbox', { name: 'Prompt', exact: true });

test('connect and drag jobs, run once and reopen with the inferred title', async ({ page }) => {
  const requests = await setup(page);
  await page.addInitScript(() => {
    Object.defineProperty(window, 'LanguageModel', {
      value: {
        availability: async () => 'available',
        create: async () => ({
          prompt: async () =>
            JSON.stringify({
              title: 'Invoice export',
              jobs: [
                { title: 'Export invoices', kind: 'implement' },
                { title: 'Test the download', kind: 'test' },
              ],
            }),
          destroy() {},
        }),
      },
    });
  });
  await page.goto('/jobs');
  await page.getByRole('link', { name: 'Workflows' }).click({ timeout: 4000 });
  await page.getByRole('button', { name: 'New workflow' }).click();
  await page.getByRole('link', { name: 'Blank workflow' }).click();
  await expect(page.getByText('Prompt API ready.')).toBeVisible();
  await expect(page.getByRole('textbox')).toHaveCount(1);
  await prompt(page).fill('Build a CSV export');
  await button(page, 'Add job').click();
  await prompt(page).fill('Verify downloaded files');
  const first = page.locator('.workflow-card__face').first();
  const second = page.locator('.workflow-card__face').nth(1);
  await button(page, 'Connect from job 1').dragTo(second);
  await expect(page.getByRole('checkbox', { name: /Build a CSV/ })).toBeChecked();
  const before = await second.boundingBox();
  await page.mouse.move(before!.x + 40, before!.y + 40);
  await page.mouse.down();
  await page.mouse.move(before!.x + 65, before!.y + 110, { steps: 6 });
  await page.mouse.up();
  await expect.poll(async () => (await second.boundingBox())!.y).toBeGreaterThan(before!.y + 40);
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
  await button(page, 'Connect from job 2').click();
  await first.click();
  await expect(page.getByRole('alert')).toContainText(/cycle/i);
  await button(page, 'Run workflow').click();
  await expect(page.getByRole('heading', { name: 'Invoice export' })).toBeVisible();
  expect(requests).toHaveLength(1);
  expect(requests[0].definition.cards).toMatchObject([
    { id: 1, title: 'Export invoices', kind: 'implement', after: [], prompt: 'Build a CSV export' },
    {
      id: 2,
      title: 'Test the download',
      kind: 'test',
      after: [1],
      prompt: 'Verify downloaded files',
    },
  ]);
  await expect(page.getByText(/Prompt API/).first()).toBeVisible();
  await page.reload();
  await expect(page.getByRole('link', { name: 'View job' })).toHaveAttribute('href', '/jobs/a0');
  await expect(page.getByText('Blocked', { exact: true })).toBeVisible();
  await button(page, 'Use as draft').click();
  await expect(prompt(page)).toHaveValue('Build a CSV export');
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
});

test('keyboard alternatives, manual metadata, validation and removal on a narrow screen', async ({
  page,
}) => {
  const requests = await setup(page);
  await page.setViewportSize({ width: 320, height: 800 });
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  await page.goto('/workflows/new');
  await button(page, 'Run workflow').click({ timeout: 4000 });
  await expect(page.getByRole('alert')).toBeVisible();
  const title = (name: string) => page.getByRole('textbox', { name, exact: true });
  await title('Workflow title').fill('Mine');
  await title('Title').fill('First');
  await prompt(page).fill('Design it');
  await page.getByRole('combobox', { name: 'Kind' }).selectOption('design');
  await button(page, 'Add job').press('Enter');
  await title('Title').fill('Second');
  await prompt(page).fill('Test it');
  const after = page.getByRole('checkbox', { name: /First/ });
  await after.press('Space');
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
  await after.press('Space');
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(0);
  await after.press('Space');
  const face = page.locator('.workflow-card__face').last();
  const start = await face.boundingBox();
  await face.press('ArrowDown');
  await expect.poll(async () => (await face.boundingBox())!.y).toBeGreaterThan(start!.y);
  await button(page, 'Remove job').click();
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(0);
  await expect(page.getByText(/Prompt API/)).toHaveCount(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320);
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual(
    [],
  );
  await button(page, 'Run workflow').click();
  await expect(page.getByRole('heading', { name: 'Mine' })).toBeVisible();
  expect(requests[0].definition.cards).toMatchObject([{ title: 'First', kind: 'design' }]);
});

// L2-090 AC3, AC4, AC6.
test('a failed response retains the draft and reuses the same submission with local metadata', async ({
  page,
}) => {
  const requests = await setup(page);
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', { value: undefined }),
  );
  let first: unknown;
  await page.route('**/api/workflows', (route) => {
    if (route.request().method() !== 'POST' || first) return route.fallback();
    first = route.request().postDataJSON();
    return route.fulfill({ status: 503, json: { title: 'Storage is unavailable' } });
  });
  await page.goto('/workflows/new');
  await prompt(page).fill('Review invoices\nKeep filters');
  await button(page, 'Run workflow').click();
  await expect(page.getByRole('alert')).toHaveText('Storage is unavailable');
  await expect(prompt(page)).toHaveValue('Review invoices\nKeep filters');
  await button(page, 'Run workflow').click();
  await expect(page.getByRole('heading', { name: 'Review invoices' })).toBeVisible();
  expect(requests[0]).toEqual(first);
  expect(requests[0].definition.cards).toMatchObject([
    { title: 'Review invoices', kind: 'review' },
  ]);
  await expect(page.getByText(/Prompt excerpt/)).toBeVisible();
});

// L2-090 AC1–2. A second consumer of the same predecessor must keep its own checkbox state.
test('a fork can be arranged and copied without stale automatic labels', async ({ page }) => {
  const requests = await setup(page);
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', { value: undefined }),
  );
  await page.goto('/workflows/new');
  await prompt(page).fill('Implement export');
  for (const name of ['Review export', 'Test export']) {
    await button(page, 'Add job').click();
    const after = page.getByRole('checkbox', { name: 'Implement export' });
    await expect(after).not.toBeChecked();
    await prompt(page).fill(name);
    await after.check();
  }
  await button(page, 'Arrange').click();
  const faces = page.locator('.workflow-card__face');
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(2);
  await expect
    .poll(async () => (await faces.nth(1).boundingBox())!.x - (await faces.nth(2).boundingBox())!.x)
    .toBe(0);
  await button(page, 'Run workflow').click();
  await button(page, 'Use as draft').click();
  expect(requests[0].definition.cards.map((card: { after: number[] }) => card.after)).toEqual([
    [],
    [1],
    [1],
  ]);
  await prompt(page).fill('Implement import');
  await expect(faces.first()).toContainText('Implement import');
});

// L2-090 AC1–2. A drop adds a card at the pointer and the keyboard can link it without dragging.
test('drop a card from the toolbar, connect it with the keyboard, and recover from validation', async ({
  page,
}) => {
  await setup(page);
  await page.goto('/workflows/new');
  await prompt(page).fill('Review invoice changes');
  const canvas = page.locator('.workflow-canvas');
  await button(page, 'Add job').dragTo(canvas, { targetPosition: { x: 500, y: 290 } });
  await expect(page.getByRole('heading', { name: 'Job 2' })).toBeVisible();
  await button(page, 'Connect from job 1').press('Enter');
  await page.locator('.workflow-card__face').last().press('Enter');
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
  await button(page, 'Run workflow').click();
  await expect(prompt(page)).toBeFocused();
  await expect(prompt(page)).toHaveAttribute('aria-invalid', 'true');
  await expect(page.getByRole('alert')).toContainText('Enter a prompt for job 2.');
  await prompt(page).fill('Test changes');
  await expect(page.getByRole('alert')).toHaveCount(0);
});

// L2-090 AC2. Scrolling is confined to the canvas, including long unbroken prompts.
for (const colorScheme of ['light', 'dark'] as const) {
  test('a connected graph works by touch on a phone in ' + colorScheme, async ({ browser }) => {
    const context = await browser.newContext({
      hasTouch: true,
      viewport: { width: 360, height: 780 },
      colorScheme,
    });
    try {
      const page = await context.newPage();
      await setup(page);
      await page.goto('/workflows/new');
      await prompt(page).fill('Test ' + 'x'.repeat(1000));
      await button(page, 'Connect from job 1').tap();
      await button(page, 'Add job').tap();
      await expect(page.getByRole('heading', { name: 'Job 2' })).toBeVisible();
      await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
      await expect(page.getByRole('checkbox', { name: /Test/ })).toBeChecked();
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
        360,
      );
      const axe = await new AxeBuilder({ page }).analyze();
      expect(
        axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious'),
      ).toEqual([]);
    } finally {
      await context.close();
    }
  });
}

// L2-090 AC5. Panning a saved graph must never leave the owner looking at an empty grid.
test('a reopened run and its copy show the selected card even far from the origin', async ({
  page,
}) => {
  await setup(page);
  await page.setViewportSize({ width: 360, height: 780 });
  await page.route('**/api/workflows/large', (route) =>
    route.fulfill({
      json: {
        id: 'large',
        definition: {
          title: 'Review export',
          cards: [
            {
              id: 7,
              x: 1200,
              y: 980,
              title: 'Review export',
              prompt: 'Review export',
              kind: 'review',
              after: [],
            },
          ],
        },
        createdAt: new Date().toISOString(),
        status: 'Succeeded',
        jobs: [{ cardId: 7, jobId: 'a7', status: 'Succeeded' }],
      } satisfies WorkflowRun,
    }),
  );
  await page.goto('/workflows/large');
  const card = page.locator('.workflow-card__face');
  await expect(card).toBeInViewport({ ratio: 0.95, timeout: 2500 });
  await button(page, 'Use as draft').click();
  await expect(prompt(page)).toBeEditable();
  await expect(card).toBeInViewport({ ratio: 0.95 });
});

// L2-091 AC1–5. Templates stay separate from runs, even across retries and edits.
async function templates(page: Page) {
  const runs = await setup(page);
  type Saved = { id: string; definition: WorkflowDefinition; revision: number };
  const saved = new Map<string, Saved>();
  const requests: Saved[] = [];
  await page.addInitScript(() =>
    Object.defineProperty(window, 'LanguageModel', { value: undefined }),
  );
  await page.route('**/api/workflows/templates**', (route) => {
    const req = route.request();
    const url = new URL(req.url());
    const id = url.pathname.split('/').pop()!;
    if (req.method() === 'DELETE') {
      if (Number(url.searchParams.get('revision')) !== saved.get(id)?.revision) {
        return route.fulfill({
          status: 409,
          json: { title: 'This template changed. Reload the list.' },
        });
      }
      saved.delete(id);
      return route.fulfill({ status: 204 });
    }
    if (req.method() === 'POST') {
      const body = req.postDataJSON() as Saved;
      requests.push(body);
      const item = { ...body, revision: body.revision + 1 };
      saved.set(item.id, item);
      return route.fulfill({ json: item });
    }
    if (id !== 'templates') return route.fulfill({ json: saved.get(id) });
    return route.fulfill({
      json: [...saved.values()].map((item) => ({
        id: item.id,
        title: item.definition.title,
        count: item.definition.cards.length,
        revision: item.revision,
      })),
    });
  });
  return { runs, saved, requests };
}

test('template from a draft can be reused, updated, copied and deleted without losing a run', async ({
  page,
}) => {
  const { runs, saved, requests } = await templates(page);
  await page.setViewportSize({ width: 320, height: 800 });
  await page.goto('/workflows/new');
  await prompt(page).fill('Review export');
  await button(page, 'Connect from job 1').click();
  await button(page, 'Add job').click();
  await expect(page.getByRole('heading', { name: 'Job 2' })).toBeVisible();
  await prompt(page).fill('Test export');
  await button(page, 'Save as template').click({ timeout: 2200 });
  await expect(page.getByRole('tab', { name: /^Templates/ })).toHaveAttribute('aria-selected', 'true');
  expect(runs).toHaveLength(0);
  expect(requests[0].definition).toMatchObject({
    title: 'Review export',
    cards: [{ kind: 'review' }, { kind: 'test', after: [1] }],
  });
  const link = page.getByRole('link', { name: /Review export/ });
  await link.press('Enter');
  await expect(page.locator('.workflow-canvas__edge')).toHaveCount(1);
  await prompt(page).fill('Audit permissions');
  await button(page, 'Update template').click();
  const updated = page.getByRole('link', { name: /Audit permissions/ });
  await updated.click();
  await expect(prompt(page)).toHaveValue('Audit permissions');
  expect(saved.size).toBe(1);
  expect(requests[1]).toMatchObject({ id: requests[0].id, revision: 1 });
  await prompt(page).fill('Design permission groups');
  await button(page, 'Save as new').click();
  await page.getByRole('link', { name: /Design permission/ }).click();
  expect(saved.size).toBe(2);
  await expect(prompt(page)).toHaveValue('Design permission groups');
  await prompt(page).fill('Rework this run');
  await button(page, 'Run workflow').click();
  await expect(button(page, 'Use as draft')).toBeVisible();
  expect(runs[0].id).not.toBe(requests[2].id);
  expect(requests[2].definition.cards[0].prompt).toBe('Design permission groups');
  await page.getByRole('link', { name: 'Workflows' }).click();
  await page.getByRole('tab', { name: /^Templates/ }).click();
  const remove = async () => {
    await button(page, 'More actions for Audit permissions').press('Enter');
    await page.getByRole('menuitem', { name: 'Delete' }).press('Enter');
  };
  await remove();
  await button(page, 'Cancel').click();
  expect(saved.size).toBe(2);
  await remove();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
  await button(page, 'Delete template').click();
  await expect(updated).toHaveCount(0);
  expect(saved.size).toBe(1);
  expect(runs).toHaveLength(1);
});

test('template save errors retain edits and reuse the original save ID', async ({ page }) => {
  const { requests } = await templates(page);
  let failed: unknown;
  await page.route('**/api/workflows/templates', (route) => {
    if (route.request().method() !== 'POST' || failed) return route.fallback();
    failed = route.request().postDataJSON();
    return route.fulfill({ status: 503, json: { title: 'Storage is unavailable' } });
  });
  await page.goto('/workflows/new');
  await prompt(page).fill('Test this change');
  await button(page, 'Save as template').click({ timeout: 2200 });
  await expect(page.getByRole('alert')).toHaveText('Storage is unavailable');
  await expect(prompt(page)).toHaveValue('Test this change');
  await button(page, 'Save as template').click();
  await expect(page.getByRole('tab', { name: /^Templates/ })).toHaveAttribute('aria-selected', 'true');
  expect(requests[0]).toEqual(failed);
});

test('a newer template version survives a stale delete, then reloads in place', async ({
  page,
}) => {
  const { saved } = await templates(page);
  const item = {
    id: 'invoice',
    revision: 1,
    definition: {
      title: 'Invoice export',
      cards: [
        { id: 1, x: 40, y: 60, title: 'Export', prompt: 'Export', kind: 'implement', after: [] },
      ],
    },
  };
  saved.set(item.id, item);
  await page.goto('/workflows?tab=templates');
  await button(page, 'More actions for Invoice export').click();
  await page.getByRole('menuitem', { name: 'Delete' }).click();
  saved.set(item.id, {
    ...item,
    revision: 2,
    definition: { ...item.definition, title: 'Updated export' },
  });
  await button(page, 'Delete template').click();
  await expect(page.getByRole('alert')).toContainText('This template changed.');
  await expect(page.getByRole('dialog')).toContainText('Updated export');
  await button(page, 'Cancel').click();
  await expect(page.getByRole('link', { name: /Updated export/ })).toBeVisible();
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual(
    [],
  );
  expect(saved.size).toBe(1);
});
