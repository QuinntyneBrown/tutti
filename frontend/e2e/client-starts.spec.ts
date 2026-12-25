// Traces to: L2-285 AC1, AC8
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { CLIENT_TOKENS, stubApi } from './stub-api';

const GALLERY = { id: 'aaaaaaaa-0000-4000-8000-000000000001', title: 'Create a client gallery' };
const BILLING = { id: 'aaaaaaaa-0000-4000-8000-000000000002', title: 'Prepare a yearly bill' };
const client = CLIENT_TOKENS[0] as { id: string; name: string };

async function open(page: Page, templates: () => { status?: number; json: unknown }, chosen: string[] = []) {
  await stubApi(page, { clientTokens: [{ ...client, allowedOrigins: [], workflows: chosen }] });
  await page.route('**/api/workflows/templates', (route) => route.fulfill(templates()));
  const sent: Record<string, unknown>[] = [];
  page.on('request', (r) => {
    if (r.method() === 'PATCH') sent.push(r.postDataJSON());
  });
  await page.goto('/settings/clients');
  await page.getByRole('button', { name: client.name }).first().click();
  const drawer = page.getByRole('dialog', { name: client.name });
  return { drawer, group: drawer.getByRole('group', { name: 'Workflows it can start' }), sent };
}

test('the owner chooses which workflows a client may start', async ({ page }) => {
  const { drawer, group, sent } = await open(page, () => ({ json: [GALLERY, BILLING] }), [BILLING.id]);
  await expect(group.getByRole('checkbox', { name: BILLING.title })).toBeChecked();
  const gallery = group.getByRole('checkbox', { name: GALLERY.title });
  await expect(gallery).not.toBeChecked();
  await gallery.focus();
  await page.keyboard.press('Space');
  await expect(gallery).toBeChecked();
  expect((await new AxeBuilder({ page }).include('.workflow-choice').analyze()).violations).toEqual([]);

  await page.setViewportSize({ width: 320, height: 700 });
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320);
  await drawer.getByRole('button', { name: 'Save changes' }).click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).toMatchObject({ workflows: [BILLING.id, GALLERY.id] });
});

test('no saved workflows, and a list that does not load', async ({ page }) => {
  let failing = true;
  const { drawer, group, sent } = await open(page, () => (failing ? { status: 503, json: {} } : { json: [] }), [GALLERY.id]);
  await expect(group.getByText("Couldn't load the saved workflows.")).toBeVisible();
  failing = false;
  await group.getByRole('button', { name: 'Try again' }).click();
  await expect(group.getByText('No saved workflows yet. Save one as a template first.')).toBeVisible();
  await drawer.getByRole('button', { name: 'Save changes' }).click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0]).not.toHaveProperty('workflows');
});

test('a run names the client that started it', async ({ page }) => {
  await stubApi(page);
  const id = 'bbbbbbbb-0000-4000-8000-000000000001';
  const run = {
    id,
    client: { id: client.id, name: 'Studio website' },
    createdAt: new Date().toISOString(),
    status: 'Running',
    hasPendingWork: true,
    jobs: [{ cardId: 1, jobId: 'cccccccc-0000-4000-8000-000000000001', status: 'Running' }],
    definition: { title: GALLERY.title, cards: [{ id: 1, x: 0, y: 0, title: 'Prepare', prompt: 'Prepare it', kind: 'client', after: [] }] },
  };
  await page.route(`**/api/workflows/${id}`, (route) => route.fulfill({ json: run }));
  await page.goto(`/workflows/${id}`);
  await expect(page.getByText('Started by Studio website')).toBeVisible();
});
