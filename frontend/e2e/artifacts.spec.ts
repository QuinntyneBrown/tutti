// L2-096, L2-097. Exercise both views and the browser's actual download.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Download, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

const report = { id: 'report', name: 'résumé.csv', size: 8, sha256: 'a'.repeat(64) };
const empty = { id: 'empty', name: 'empty.txt', size: 0, sha256: 'b'.repeat(64) };
const parent = { jobId: 'i9', title: 'Run the nightly sync tests', files: [report, empty] };
const generated = {
  jobId: 'c7',
  title: 'Design the invoice reminders',
  cardId: 1,
  taskNumber: 1,
  files: [{ ...report, id: 'second', size: 2048 }],
};
const parentUrl = '/api/jobs/i9/artifacts';
const runUrl = '/api/workflows/nightly/artifacts';
const region = (page: Page) => page.getByRole('region', { name: 'Artifacts' });
const action = (page: Page, name: string) =>
  region(page).getByRole('button', { name, exact: true });
const bytes = Buffer.from([0, 255, 1, 2, 3, 4, 5, 6]);

async function contents(download: Download) {
  const chunks: Buffer[] = [];
  for await (const chunk of await download.createReadStream()) chunks.push(chunk);
  return Buffer.concat(chunks);
}

async function workflow(page: Page, complete = true) {
  let finished = complete;
  const card = {
    id: 1,
    title: parent.title,
    prompt: 'Run tests',

    x: 40,
    y: 60,
    after: [],
  };
  await page.route('**/api/workflows/nightly', (route) =>
    route.fulfill({
      json: {
        id: 'nightly',
        status: finished ? 'Succeeded' : 'Running',
        count: 2,
        createdAt: new Date().toISOString(),
        definition: { title: 'Nightly', cards: [card] },
        jobs: [{ cardId: 1, jobId: 'i9', status: 'Succeeded' }],
        taskLists: [
          {
            parentId: 'i9',
            cardId: 1,
            state: 'Queued',
            tasks: [
              {
                jobId: 'c7',
                title: generated.title,

                prompt: 'Design',
                status: finished ? 'Succeeded' : 'Running',
              },
            ],
          },
        ],
      },
    }),
  );
  await page.route('**' + runUrl, (route) =>
    route.fulfill({
      json: [{ ...parent, cardId: 1 }, ...(finished ? [generated] : [])],
    }),
  );
  return () => {
    finished = true;
  };
}

test('download from a job by keyboard without leaving its output or history', async ({ page }) => {
  await stubApi(page);
  await page.route('**/api/jobs/i9/events', (route) =>
    route.fulfill({
      json: [{ type: 'JobCreated', origin: 'peer', at: new Date().toISOString() }],
    }),
  );
  await page.route('**' + parentUrl, (route) => route.fulfill({ json: [parent] }));
  await page.route('**' + parentUrl + '/report', (route) =>
    route.fulfill({ body: bytes, contentType: 'application/octet-stream' }),
  );
  await page.goto('/jobs/i9');
  await expect(region(page).getByRole('heading', { name: 'Artifacts 2' })).toBeVisible();
  await expect(region(page).getByText('8 B', { exact: true })).toBeVisible();
  await expect(region(page).getByText('0 B', { exact: true })).toBeVisible();
  const button = action(page, 'Download résumé.csv');
  await button.focus();
  await page.keyboard.press('Tab');
  await page.keyboard.press('Shift+Tab');
  await expect(button).toBeFocused();
  expect(await button.evaluate((b) => getComputedStyle(b).outlineStyle)).not.toBe('none');
  const pending = page.waitForEvent('download');
  await page.keyboard.press('Enter');
  const file = await pending;
  expect(file.suggestedFilename()).toBe(report.name);
  expect(await contents(file)).toEqual(bytes);
  await expect(page).toHaveURL(/\/jobs\/i9$/);
  await expect(page.getByRole('heading', { name: 'Output', exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'History' })).toBeVisible();
});

test('run groups same-name files, polls for finished tasks and scopes each download to its job', async ({
  page,
}) => {
  await stubApi(page);
  const finish = await workflow(page, false);
  const childBytes = Buffer.alloc(2048, 91);
  await page.route('**' + runUrl + '/i9/report', (route) =>
    route.fulfill({ body: bytes, contentType: 'application/octet-stream' }),
  );
  await page.route('**' + runUrl + '/c7/second', (route) =>
    route.fulfill({ body: childBytes, contentType: 'application/octet-stream' }),
  );
  await page.goto('/workflows/nightly');
  await expect(region(page).getByRole('link', { name: 'Job 1 · ' + parent.title })).toHaveAttribute(
    'href',
    '/jobs/i9',
  );
  await expect(region(page).getByRole('link')).toHaveCount(3);
  await expect(region(page).getByRole('link', { name: 'Open in library: résumé.csv' })).toHaveAttribute('href', '/artifacts?q=report');
  await expect(region(page).getByRole('link', { name: 'Open in library: empty.txt' })).toHaveAttribute('href', '/artifacts?q=empty');
  finish();
  const label = 'Job 1 · Task 1 · ' + generated.title;
  await expect(region(page).getByRole('link', { name: label })).toHaveAttribute(
    'href',
    '/jobs/c7',
    { timeout: 9000 },
  );
  await expect(region(page).getByRole('heading', { name: 'Artifacts 3' })).toBeVisible();
  await expect(region(page).getByText('2 KB')).toBeVisible();
  for (const [job, expected] of [
    ['Job 1 · ' + parent.title, bytes],
    [label, childBytes],
  ] as const) {
    const pending = page.waitForEvent('download');
    await action(page, 'Download résumé.csv from ' + job).click();
    const file = await pending;
    expect(file.suggestedFilename()).toBe(report.name);
    expect(await contents(file)).toEqual(expected);
  }
  await expect(page.getByRole('region', { name: 'Workflow graph' })).toBeVisible();
  await region(page).getByRole('link', { name: label }).click();
  await expect(page).toHaveURL(/\/jobs\/c7$/);
});

test('an empty list leaves the finished job unchanged', async ({ page }) => {
  await stubApi(page);
  await page.route('**' + parentUrl, (route) => route.fulfill({ json: [] }));
  const response = page.waitForResponse('**' + parentUrl, { timeout: 7000 });
  await page.goto('/jobs/i9');
  await response;
  await expect(region(page)).toHaveCount(0);
  await expect(page.getByRole('heading', { name: 'Output', exact: true })).toBeVisible();
});

function hold() {
  let release!: () => void;
  const wait = new Promise<void>((resolve) => {
    release = resolve;
  });
  return { wait, release };
}

test('failed lists and downloads are retryable in place and block only the pending action', async ({
  page,
}) => {
  await stubApi(page);
  const loading = hold();
  const pending = hold();
  let lists = 0;
  let downloads = 0;
  await page.route('**' + parentUrl, async (route) => {
    await loading.wait;
    if (!lists++) return route.fulfill({ status: 503 });
    return route.fulfill({ json: [parent] });
  });
  await page.route('**' + parentUrl + '/report', async (route) => {
    await pending.wait;
    if (!downloads++) return route.fulfill({ status: 503 });
    return route.fulfill({ body: bytes, contentType: 'application/octet-stream' });
  });
  await page.goto('/jobs/i9');
  await expect(region(page).getByRole('status')).toHaveText('Loading files…');
  loading.release();
  await expect(region(page).getByRole('alert')).toContainText('Couldn’t load files.');
  await action(page, 'Try again').click();
  await action(page, 'Download résumé.csv').click();
  const waiting = action(page, 'Downloading… résumé.csv');
  await expect(waiting).toBeDisabled();
  await expect(waiting).toHaveAttribute('aria-busy', 'true');
  await expect(action(page, 'Download empty.txt')).toBeEnabled();
  pending.release();
  await expect(region(page).getByRole('alert')).toContainText('Couldn’t download this file.');
  await expect(page).toHaveURL(/\/jobs\/i9$/);
  const file = page.waitForEvent('download');
  await action(page, 'Try again résumé.csv').click();
  expect(await contents(await file)).toEqual(bytes);
  await expect(region(page).getByRole('alert')).toHaveCount(0);
  await expect(action(page, 'Download résumé.csv')).toBeEnabled();
  expect([lists, downloads]).toEqual([2, 2]);
});

for (const colorScheme of ['light', 'dark'] as const) {
  test('artifacts fit at 320 px and work by touch in ' + colorScheme, async ({ browser }) => {
    const context = await browser.newContext({
      colorScheme,
      hasTouch: true,
      viewport: { width: 320, height: 780 },
    });
    try {
      const page = await context.newPage();
      await stubApi(page);
      await workflow(page);
      const filename = 'outings-'.repeat(20) + 'é.json';
      const task = { ...generated, files: [{ ...report, name: filename }] };
      for (const view of ['job', 'run']) {
        const listing = view === 'job' ? '/api/jobs/c7/artifacts' : runUrl;
        const download = listing + (view === 'job' ? '' : '/c7') + '/report';
        await page.route('**' + listing, (route) => route.fulfill({ json: [task] }));
        await page.route('**' + download, (route) =>
          route.fulfill({ body: bytes, contentType: 'application/octet-stream' }),
        );
        await page.goto(view === 'job' ? '/jobs/c7' : '/workflows/nightly');
        const button = region(page).getByRole('button', { name: /^Download outings-/ });
        await expect(button).toBeVisible();
        await expect(region(page)).toContainText(filename);
        expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
          320,
        );
        const violations = (await new AxeBuilder({ page }).include('app-artifact-list').analyze())
          .violations;
        expect(violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual(
          [],
        );
        const pending = page.waitForEvent('download');
        await button.tap();
        const file = await pending;
        expect(file.suggestedFilename()).toBe(filename);
        expect(await contents(file)).toEqual(bytes);
      }
    } finally {
      await context.close();
    }
  });
}
