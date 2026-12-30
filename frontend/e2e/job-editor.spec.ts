// L2-319: Full-page master-detail job editor with Monaco (Prompt/JSON), virtualized template list, and deep linking.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { JobEditorPageObject } from './pages/job-editor-page';
import { stubApi } from './stub-api';

interface SavedTemplate {
  id: string;
  revision: number;
  definition: Record<string, unknown>;
}

function makeTemplates(count = 250): Map<string, SavedTemplate> {
  const map = new Map<string, SavedTemplate>();
  for (let i = 1; i <= count; i++) {
    const id = `tpl-${String(i).padStart(3, '0')}`;
    const isParam = i % 3 === 0;
    const isLocal = i % 5 === 0;
    const tier = i % 4 === 0 ? 'frontier' : i % 4 === 1 ? 'deep-work' : i % 4 === 2 ? 'balanced' : 'fast';
    const title = i === 12 ? 'Alpha release notes' : `Job template ${String(i).padStart(3, '0')}`;
    map.set(id, {
      id,
      revision: 1,
      definition: {
        title,
        prompt: isParam
          ? `Run ${title} for {{service}}.`
          : `Execute ${title} cleanly.`,
        priority: 'normal',
        maxAttempts: 3,
        pushBranch: false,
        modelTier: tier,
        ...(isLocal ? { localOnly: true } : {}),
        ...(isParam ? { parameters: [{ name: 'service', defaultValue: 'billing' }] } : {}),
      },
    });
  }
  return map;
}

async function setup(page: Page, count = 250) {
  await stubApi(page);
  const templates = makeTemplates(count);
  const jobs: Record<string, unknown>[] = [];

  await page.route('**/api/jobs/templates**', async (route) => {
    const req = route.request();
    const path = new URL(req.url()).pathname;
    if (req.method() === 'GET' && path === '/api/jobs/templates') {
      const list = [...templates.values()].map((t) => ({
        id: t.id,
        title: t.definition['title'],
        parameterCount: ((t.definition['parameters'] as unknown[]) ?? []).length,
        revision: t.revision,
        modelTier: t.definition['modelTier'],
        localOnly: !!t.definition['localOnly'],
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
    const jobId = `je-job-${jobs.length + 1}`;
    jobs.push({ jobId, ...body });
    return route.fulfill({ status: 202, json: { jobId, status: 'Queued', deduplicated: false } });
  });

  return { templates, jobs };
}

test('opens from New job preserving draft, virtual-scrolls 250 templates, deep-links and round-trips Prompt/JSON', async ({ page }) => {
  const { templates, jobs } = await setup(page, 250);
  const editor = new JobEditorPageObject(page);

  await page.goto('/jobs');
  await page.evaluate(() => localStorage.setItem('tutti.manualJobTitle', 'true'));
  await page.reload();

  // Open New job dialog and transition to full-page editor preserving draft.
  await page.getByRole('button', { name: 'New job' }).click();
  const dialog = page.getByRole('dialog', { name: 'New job' });
  await dialog.getByLabel('Title').fill('Draft carried over');
  await dialog.getByLabel('Prompt').fill('Carry me into Monaco.');
  await dialog.getByRole('button', { name: 'Open full editor' }).click();

  await expect(page).toHaveURL(/\/jobs\/editor$/);
  await expect(editor.titleInput).toHaveValue('Draft carried over');
  await expect.poll(() => editor.editorText()).toContain('Carry me into Monaco.');

  // Verify virtual scrolling keeps DOM bounded for 250 templates.
  await expect(editor.viewport).toBeVisible();
  const renderedCount = await editor.renderedRows.count();
  expect(renderedCount).toBeGreaterThan(0);
  expect(renderedCount).toBeLessThan(60);

  // Filter & search sync to URL query params.
  await editor.searchInput.fill('Alpha');
  await editor.setFilter('Parameters', 'parameterized');
  await editor.setFilter('Model tier', 'frontier');
  await expect(page).toHaveURL(/q=Alpha/);
  await expect(page).toHaveURL(/params=parameterized/);
  await expect(page).toHaveURL(/tier=frontier/);

  // Click template row to put it in context and update URL.
  await page.getByRole('button', { name: /Alpha release notes/ }).click();
  await expect(page).toHaveURL(/\/jobs\/editor\/tpl-012/);
  await expect.poll(() => editor.editorText()).toContain('Run Alpha release notes for {{service}}.');

  // Hard reload deep link restores filters + selection + editor content.
  await page.reload();
  await expect(editor.searchInput).toHaveValue('Alpha');
  await expect.poll(() => editor.editorText()).toContain('Run Alpha release notes for {{service}}.');

  // A named peer survives JSON editing, template save and parameter resolution.
  await page.getByRole('radiogroup', { name: 'Run on' }).getByRole('radio', { name: 'By computer name' }).click();
  await page.getByRole('combobox', { name: 'Computer name' }).selectOption({ label: "Kofi's ThinkPad" });
  // Toggle JSON mode and verify definition content.
  await editor.jsonModeButton.click();
  await expect.poll(() => editor.editorText()).toContain('"modelTier": "frontier"');
  await expect.poll(() => editor.editorText()).toContain("Kofi's ThinkPad");
  await editor.promptModeButton.click();

  // Save/update template and run with parameter dialog.
  await page.getByRole('button', { name: 'Update template' }).click();
  await expect(page.getByText('rev 2')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Queue job' })).toBeEnabled();

  await page.getByRole('button', { name: 'Queue job' }).click();
  const runDialog = page.getByRole('dialog', { name: 'Run job' });
  await expect(runDialog).toBeVisible();
  await runDialog.getByRole('button', { name: 'Queue job' }).click();
  await expect.poll(() => jobs.length).toBe(1);

  expect(jobs[0]['definition']).toMatchObject({ externalOnly: true, targetComputer: { name: "Kofi's ThinkPad" } });

  // Delete template with inline confirmation.
  await page.getByRole('button', { name: 'Delete' }).click();
  await page.getByRole('button', { name: 'Delete template' }).click();
  await expect.poll(() => templates.has('tpl-012')).toBe(false);
  await expect(page).toHaveURL(/\/jobs\/editor(?:\?|$)/);
});

for (const theme of ['light', 'dark'] as const) {
  for (const width of [320, 1280] as const) {
    test(`Job editor fits at ${width}px and passes axe in ${theme}`, async ({ page }) => {
      await page.setViewportSize({ width, height: 740 });
      await setup(page, 20);
      await page.goto('/jobs/editor/tpl-012');
      await page.evaluate((t) => document.documentElement.setAttribute('data-theme', t), theme);
      const editor = new JobEditorPageObject(page);
      await expect(page.locator('app-job-monaco-editor')).toBeVisible();
      await editor.expectNoHorizontalOverflow();
      const axe = await new AxeBuilder({ page })
        .exclude('.monaco-editor')
        .analyze();
      expect(axe.violations).toEqual([]);
    });
  }
}
