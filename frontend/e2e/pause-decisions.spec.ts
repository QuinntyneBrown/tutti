// Traces to: L2-286 AC1–2, AC4–5. The real editor and run page with isolated owner responses.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import type { WorkflowDefinition, WorkflowRun } from '../projects/tutti/src/app/workflows/workflow';
import { stubApi } from './stub-api';

const definition: WorkflowDefinition = {
  title: 'Client gallery',
  cards: [
    {
      id: 1,
      kind: 'implement',
      prompt: 'Pick the photos',
      title: 'Pick the photos',
      after: [],
      x: 40,
      y: 60,
    },
    {
      id: 2,
      kind: 'pause',
      prompt: 'Look at the photos.',
      title: 'Approve the photos',
      after: [1],
      x: 348,
      y: 60,
      decision: {
        approval: true,
        backTo: 1,
        rounds: 2,
        questions: [
          { name: 'message', text: 'Message to the client', type: 'text', required: false },
          {
            name: 'who',
            text: 'Who can see it?',
            type: 'choice',
            options: ['Only the client', 'Anyone'],
          },
          {
            name: 'sizes',
            text: 'Which sizes?',
            type: 'choices',
            options: ['Small', 'Large'],
            required: false,
          },
          { name: 'photos', text: 'Which photos?', type: 'files' },
        ],
      },
    },
    { id: 3, kind: 'implement', prompt: 'Publish', title: 'Publish', after: [2], x: 656, y: 60 },
  ],
};
const picture = Buffer.from(
  'R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==',
  'base64',
);

async function setup(page: Page) {
  await stubApi(page);
  const run: WorkflowRun = {
    id: 'current',
    createdAt: new Date().toISOString(),
    definition,
    status: 'Paused',
    count: 2,
    jobs: [
      { cardId: 1, jobId: 'picked', status: 'Succeeded' },
      { cardId: 3, jobId: 'held', status: 'Blocked', deferred: true },
    ],
    pauses: [{ cardId: 2, status: 'Paused', email: 'Off' }],
  };
  const api = {
    run,
    decisions: [] as Record<string, unknown>[],
    drafts: [] as Record<string, unknown>[],
    submitted: [] as WorkflowDefinition[],
    reply: { status: 204 } as { status: number; json?: unknown },
    draft: undefined as unknown,
  };
  await page.route('**/api/workflows**', async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname.replace('/api/workflows', '');
    if (path.endsWith('/preview'))
      return route.fulfill({ contentType: 'image/gif', body: picture });
    if (path === '/current/pauses/2')
      return route.fulfill({
        json: {
          status: 'Paused',
          round: run.pauses![0].decisions?.length ?? 0,
          draft: api.draft,
          files: [
            {
              jobId: 'picked',
              cardId: 1,
              title: 'Pick the photos',
              files: [
                { id: 'a', name: 'harbour.jpg', size: 3 },
                { id: 'b', name: 'notes.txt', size: 3 },
              ],
            },
          ],
        },
      });
    if (path.endsWith('/draft')) {
      api.drafts.push(request.postDataJSON());
      return route.fulfill({ status: 204 });
    }
    if (path.endsWith('/decide')) {
      api.decisions.push(request.postDataJSON());
      return route.fulfill(api.reply);
    }
    if (path === '/templates/saved')
      return route.fulfill({ json: { id: 'saved', definition, revision: 1 } });
    if (path === '' && request.method() === 'POST') {
      api.submitted.push(request.postDataJSON().definition);
      return route.fulfill({ status: 202, json: run });
    }
    if (path === '/current') return route.fulfill({ json: run });
    if (path === '/email') return route.fulfill({ json: { configured: false } });
    return route.fulfill({ json: [] });
  });
  return api;
}

async function checkLayout(page: Page) {
  for (const width of [320, 768, 1280]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      width,
    );
  }
  const results = await new AxeBuilder({ page }).analyze();
  expect(
    results.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious'),
  ).toEqual([]);
}

test('answers, keeps them after a refusal, and approves', async ({ page }) => {
  const api = await setup(page);
  api.draft = { answers: { message: 'Hello' } };
  await page.goto('/workflows/current');
  const panel = page.getByRole('region', { name: 'Paused · Step 2' });
  await expect(panel.getByRole('textbox', { name: 'Message to the client' })).toHaveValue('Hello');
  await expect(panel.getByRole('button', { name: 'Continue' })).toHaveCount(0);
  await expect(panel.locator('img')).toHaveCount(1);
  await checkLayout(page);

  await panel.getByRole('radio', { name: 'Only the client' }).check();
  await panel.getByRole('checkbox', { name: 'Large' }).check();
  await expect.poll(() => api.drafts.length).toBe(1);
  api.reply = { status: 400, json: { errors: { photos: ['Choose at least one file.'] } } };
  await panel.getByRole('button', { name: 'Approve' }).click();
  await expect(panel.getByRole('alert')).toHaveText('Choose at least one file.');
  await expect(panel.getByRole('radio', { name: 'Only the client' })).toBeChecked();

  await panel.getByRole('checkbox', { name: 'harbour.jpg' }).check();
  api.reply = { status: 503 };
  await panel.getByRole('button', { name: 'Approve' }).click();
  await expect(panel.getByText('Your answers are kept.')).toBeVisible();
  api.reply = { status: 204 };
  await panel.getByRole('button', { name: 'Approve' }).click();
  await expect.poll(() => api.decisions.length).toBe(3);
  expect(api.decisions[2]).toEqual({
    round: 0,
    approve: true,
    answers: {
      message: 'Hello',
      who: 'Only the client',
      sizes: ['Large'],
      photos: [{ jobId: 'picked', artifactId: 'a' }],
    },
  });
});

test('sends the work back with a reason, then stops the branch, and shows both', async ({
  page,
}) => {
  const api = await setup(page);
  await page.goto('/workflows/current');
  const panel = page.getByRole('region', { name: 'Paused · Step 2' });
  await panel.getByRole('button', { name: 'Decline' }).click();
  await expect(
    panel.getByText('Goes back to step 1, Pick the photos, with your reason. Round 1 of 2.'),
  ).toBeVisible();
  await panel.getByRole('textbox', { name: 'Why do you decline?' }).fill('Too dark.');
  await panel.getByRole('button', { name: 'Send back' }).click();
  await expect
    .poll(() => api.decisions)
    .toEqual([{ round: 0, approve: false, reason: 'Too dark.' }]);

  const at = new Date().toISOString();
  api.run.pauses = [
    {
      cardId: 2,
      status: 'Paused',
      email: 'Off',
      decisions: [
        { decision: 'sent-back', at, reason: 'Too dark.' },
        { decision: 'sent-back', at, reason: 'Still dark.' },
      ],
    },
  ];
  await page.reload();
  const history = page.getByRole('region', { name: 'Decisions · Step 2' });
  await expect(history.getByText('Sent back, round 2')).toBeVisible();
  await expect(history.getByText('Too dark.')).toBeVisible();
  await panel.getByRole('button', { name: 'Decline' }).click();
  await expect(panel.getByRole('button', { name: 'Stop this branch' })).toBeVisible();
});

test('sets what a pause asks', async ({ page }) => {
  const api = await setup(page);
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  const plain = structuredClone(definition);
  delete plain.cards[1].decision;
  await page.route('**/api/workflows/templates/saved', (route) =>
    route.fulfill({ json: { id: 'saved', definition: plain, revision: 1 } }),
  );
  await page.goto('/workflows/new?template=saved');
  await page
    .getByRole('button', { name: /Approve the photos|Pause 2/ })
    .first()
    .click();
  await page.getByRole('checkbox', { name: 'Ask for approval' }).check();
  await page.getByLabel('If declined').selectOption('1');
  await page.getByLabel('Rounds at most').selectOption('4');
  await page.getByRole('button', { name: 'Add question' }).click();
  const question = page.getByRole('group', { name: 'Question 1' });
  await question.getByRole('textbox', { name: 'Question' }).fill('Which price?');
  await question.getByRole('textbox', { name: 'Name' }).fill('price');
  await question.getByRole('combobox', { name: 'Answer' }).selectOption('choice');
  await question.getByRole('textbox', { name: 'Options' }).fill('250\n300\n');
  await checkLayout(page);
  await page.getByRole('button', { name: /^Run/ }).first().click();
  await expect.poll(() => api.submitted.length).toBe(1);
  expect(api.submitted[0].cards[1].decision).toEqual({
    approval: true,
    backTo: 1,
    rounds: 4,
    questions: [{ name: 'price', text: 'Which price?', type: 'choice', options: ['250', '300'] }],
  });
});
