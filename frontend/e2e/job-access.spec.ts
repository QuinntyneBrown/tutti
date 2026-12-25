// Traces to: L2-288 AC1–2, AC4, AC7. The real pages with isolated owner responses.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

async function checkLayout(page: Page) {
  for (const width of [320, 768, 1280]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
  }
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual([]);
}

test('adds, changes and removes a folder', async ({ page }) => {
  await stubApi(page);
  let folders: { name: string; path: string; access: string }[] = [];
  let failing = true;
  let refuse = true;
  await page.route('**/api/node/access**', async (route) => {
    const request = route.request();
    if (request.method() === 'GET') return route.fulfill(failing ? { status: 503, json: {} } : { json: { folders } });
    if (request.method() === 'DELETE') {
      folders = [];
      return route.fulfill({ status: 204 });
    }
    if (refuse) {
      refuse = false;
      return route.fulfill({ status: 400, json: { errors: { path: ['There is no such folder on this computer.'] } } });
    }
    const body = request.postDataJSON();
    const name = decodeURIComponent(new URL(request.url()).pathname.split('/').pop()!);
    folders = [{ name: body.name ?? name, path: body.path, access: body.access }];
    return route.fulfill({ json: folders[0] });
  });
  await page.goto('/settings/job-access');
  await expect(page.getByText('Couldn’t load job access.')).toBeVisible();
  failing = false;
  await page.getByRole('button', { name: 'Try again' }).click();
  const panel = page.getByRole('region', { name: 'Local folders' });
  await expect(panel.getByText('No folders. Jobs see only their own.')).toBeVisible();

  await panel.getByRole('button', { name: 'Add folder' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Add folder' }).click();
  await expect(dialog.getByText('Give the folder a name.')).toBeVisible();
  await dialog.getByRole('textbox', { name: 'Name' }).fill('Photo library');
  await dialog.getByRole('textbox', { name: 'Folder on this computer' }).fill('D:\\Photos\\Library');
  await dialog.getByRole('button', { name: 'Add folder' }).click();
  await expect(dialog.getByText('There is no such folder on this computer.')).toBeVisible();
  await dialog.getByRole('combobox', { name: 'Access' }).selectOption('read');
  await expect(dialog.getByText('this prevents mistakes, not misuse')).toBeVisible();
  await checkLayout(page);
  await dialog.getByRole('button', { name: 'Add folder' }).click();
  await expect(panel.getByText('D:\\Photos\\Library · Read only: jobs get a copy')).toBeVisible();
  await checkLayout(page);

  await panel.getByRole('button', { name: 'Edit Photo library' }).click();
  await dialog.getByRole('textbox', { name: 'Name' }).fill('Library');
  await dialog.getByRole('combobox', { name: 'Access' }).selectOption('write');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(panel.getByText('D:\\Photos\\Library · Read and write')).toBeVisible();
  await panel.getByRole('button', { name: 'Edit Library' }).click();
  await dialog.getByRole('button', { name: 'Remove' }).click();
  await expect(panel.getByText('No folders. Jobs see only their own.')).toBeVisible();
});

test('a step asks for a folder by name, and says when nobody has it', async ({ page }) => {
  await stubApi(page);
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  const definition = {
    title: 'Upload photos',
    cards: [{ id: 1, kind: 'custom', title: 'Upload', prompt: 'Upload the photos', after: [], x: 40, y: 60, access: { folders: ['Contracts'] } }],
  };
  const sent: (typeof definition)[] = [];
  await page.route('**/api/workflows**', (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/templates/saved')) return route.fulfill({ json: { id: 'saved', definition, revision: 1 } });
    if (path.endsWith('/access')) return route.fulfill({ json: { folders: [{ name: 'photo-library', computers: ['Studio Mac'] }] } });
    if (route.request().method() === 'POST') {
      sent.push(route.request().postDataJSON().definition);
      return route.fulfill({ status: 503, json: { title: 'Try again shortly.' } });
    }
    return route.fulfill({ json: [] });
  });
  await page.goto('/workflows/new?template=saved');
  const access = page.getByRole('group', { name: 'Access' });
  await expect(access.getByText('On Studio Mac')).toBeVisible();
  await expect(access.getByText('No computer online offers it.')).toBeVisible();
  await access.getByRole('checkbox', { name: 'Folder: photo-library' }).check();
  await access.getByRole('checkbox', { name: 'Folder: Contracts' }).click();
  await expect(access.getByRole('checkbox', { name: 'Folder: Contracts' })).toHaveCount(0);
  await checkLayout(page);
  await page.getByRole('button', { name: /^Run/ }).first().click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0].cards[0].access).toEqual({ folders: ['photo-library'] });
});
