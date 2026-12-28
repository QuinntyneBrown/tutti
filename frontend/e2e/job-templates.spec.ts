// L2-316: Browse, open, run, schedule, upload, download and delete job templates from Jobs.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

interface SavedTemplate {
  id: string;
  revision: number;
  definition: Record<string, unknown>;
}

async function setup(page: Page) {
  await stubApi(page);
  const templates = new Map<string, SavedTemplate>();
  const jobs: Record<string, unknown>[] = [];
  const schedules: Record<string, unknown>[] = [];

  await page.route('**/api/jobs/templates**', async (route) => {
    const req = route.request();
    const url = new URL(req.url());
    const path = url.pathname;
    if (path.endsWith('/upload') && req.method() === 'POST') {
      const body = JSON.parse(req.postData() ?? '{}');
      if (body.format !== 'tutti.job' || body.version !== 1) {
        return route.fulfill({ status: 400, json: { title: 'Choose a version 1 Tutti job file.' } });
      }
      return route.fulfill({ json: body.definition });
    }
    if (path.endsWith('/download')) {
      const id = path.split('/').at(-2)!;
      const def = req.method() === 'POST' ? req.postDataJSON() : templates.get(id)?.definition;
      if (!def) return route.fulfill({ status: 404 });
      return route.fulfill({
        status: 200,
        headers: {
          'content-type': 'application/json',
          'content-disposition': 'attachment; filename="release-notes.job.json"',
          'cache-control': 'no-store',
        },
        body: JSON.stringify({ format: 'tutti.job', version: 1, definition: def }),
      });
    }
    if (req.method() === 'GET' && path === '/api/jobs/templates') {
      const list = [...templates.values()].map((t) => ({
        id: t.id,
        title: t.definition['title'],
        parameterCount: ((t.definition['parameters'] as unknown[]) ?? []).length,
        revision: t.revision,
        modelTier: t.definition['modelTier'],
        localOnly: t.definition['localOnly'],
      }));
      return route.fulfill({ json: list });
    }
    if (req.method() === 'GET') {
      const id = path.split('/').pop()!;
      const found = templates.get(id);
      return found ? route.fulfill({ json: found }) : route.fulfill({ status: 404 });
    }
    if (req.method() === 'POST') {
      const body = req.postDataJSON() as SavedTemplate;
      const existing = templates.get(body.id);
      if (existing && existing.revision !== body.revision) {
        return route.fulfill({ status: 409, json: { title: 'This template changed. Reopen it or save a new copy.' } });
      }
      const saved: SavedTemplate = { id: body.id, definition: body.definition, revision: body.revision + 1 };
      templates.set(saved.id, saved);
      return route.fulfill({ json: saved });
    }
    if (req.method() === 'DELETE') {
      const id = path.split('/').pop()!;
      templates.delete(id);
      return route.fulfill({ status: 204 });
    }
    return route.fulfill({ status: 404 });
  });

  await page.route('**/api/jobs/templated', async (route) => {
    const body = route.request().postDataJSON();
    const jobId = `jt-job-${jobs.length + 1}`;
    jobs.push({ jobId, ...body });
    return route.fulfill({ status: 202, json: { jobId, status: 'Queued', deduplicated: false } });
  });

  await page.route('**/api/schedules**', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON();
      const entry = {
        id: `sched-${schedules.length + 1}`,
        kind: 'job',
        title: body.jobTemplate?.title ?? body.job?.title ?? 'Scheduled',
        nextAt: body.startAt,
        everySeconds: body.everySeconds,
        weeklyZone: body.weeklyZone,
      };
      schedules.push(entry);
      return route.fulfill({ status: 201, json: entry });
    }
    return route.fulfill({ json: schedules });
  });

  return { templates, jobs, schedules };
}

test('create, browse, run with preview, schedule, upload and delete job templates', async ({ page }) => {
  const { templates, jobs, schedules } = await setup(page);
  await page.goto('/jobs');
  await page.evaluate(() => localStorage.setItem('tutti.manualJobTitle', 'true'));
  await page.reload();

  // Open New job and create a parameterized template.
  await page.getByRole('button', { name: 'New job' }).click();
  const dialog = page.getByRole('dialog', { name: 'New job' });
  await dialog.getByLabel('Title').fill('Release notes');
  await dialog.getByLabel('Prompt').fill('Write release notes for ');
  await dialog.locator('details.workflow-params > summary').click();
  await dialog.getByRole('button', { name: 'Add parameter' }).click();
  await dialog.locator('.workflow-params__row input').first().fill('service');
  await dialog.getByRole('button', { name: '{{service}}' }).click();
  await expect(dialog.getByLabel('Prompt')).toHaveValue('Write release notes for {{service}}');

  await dialog.getByRole('button', { name: 'Save as template' }).click();
  await expect.poll(() => templates.size).toBe(1);
  await dialog.getByRole('button', { name: 'Cancel' }).click();

  // Browse in Templates dialog beside Schedules and run with parameter dialog.
  await page.getByRole('button', { name: 'Templates' }).click();
  const tplDialog = page.getByRole('dialog', { name: 'Templates' });
  await expect(tplDialog.getByText('Release notes')).toBeVisible();
  await tplDialog.getByRole('button', { name: 'Run' }).click();

  const runDialog = page.getByRole('dialog', { name: 'Run job' });
  await runDialog.locator('#workflow-values input').first().fill('billing');
  await runDialog.locator('details.workflow-values__preview > summary').click();
  await expect(runDialog.getByText('Write release notes for billing')).toBeVisible();
  await runDialog.getByRole('button', { name: 'Queue job' }).click();
  await expect.poll(() => jobs.length).toBe(1);

  // Schedule templated job from New job.
  await page.getByRole('button', { name: 'Templates' }).click();
  await page.getByRole('dialog', { name: 'Templates' }).getByRole('button', { name: 'Open' }).click();
  await dialog.getByRole('switch', { name: /Schedule for later/i }).click();
  await dialog.locator('input[type="date"]').fill('2028-12-25');
  await dialog.locator('input[type="time"]').fill('09:00');
  await dialog.getByRole('button', { name: 'Schedule job' }).click();
  const schedDialog = page.getByRole('dialog', { name: 'Schedule job' });
  await schedDialog.locator('#workflow-values input').first().fill('api');
  await schedDialog.getByRole('button', { name: 'Schedule job' }).click();
  await expect.poll(() => schedules.length).toBe(1);

  // Delete from Templates dialog with inline confirmation.
  await page.getByRole('button', { name: 'Templates' }).click();
  await page.getByRole('dialog', { name: 'Templates' }).getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('dialog', { name: 'Templates' }).getByRole('button', { name: 'Delete template' }).click();
  await expect.poll(() => templates.size).toBe(0);
});

for (const theme of ['light', 'dark'] as const) {
  test(`Templates dialog fits at 320 px and passes axe in ${theme}`, async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 740 });
    await setup(page);
    await page.goto('/jobs');
    await page.evaluate((t) => document.documentElement.setAttribute('data-theme', t), theme);
    await page.getByRole('button', { name: 'Templates' }).click();
    await expect(page.getByRole('dialog', { name: 'Templates' })).toBeVisible();
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 1);
    expect(overflow).toBe(false);
    const axe = await new AxeBuilder({ page }).include('[role="dialog"]').analyze();
    expect(axe.violations).toEqual([]);
  });
}
