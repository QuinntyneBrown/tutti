// L2-324. Library management at both primary breakpoints.
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

for (const width of [390, 1280])
  test('Manage an artifact at ' + width, async ({ page }) => {
    await page.setViewportSize({ width, height: 844 });
    await stubApi(page);
    let file = {
      id: 'abc',
      name: 'family.json',
      description: '',
      size: 615,
      node: 'Studio',
      contentType: 'application/json',
      updated: '2026-12-29T12:00:00Z',
      sha256: 'a'.repeat(64),
      path: '/artifacts/abc/content',
    };
    let exists = true;
    await page.route('**/api/artifacts**', async (route) => {
      const req = route.request();
      if (req.method() === 'PATCH') file = { ...file, ...req.postDataJSON() };
      if (req.method() === 'DELETE') exists = false;
      if (req.method() === 'POST') exists = true;
      const q = new URL(req.url()).searchParams.get('q') ?? '';
      const items = exists && file.name.includes(q) ? [{ file, available: true }] : [];
      await route.fulfill({ json: req.method() === 'GET' ? { total: items.length, items } : file });
    });
    await page.goto('/artifacts');
    const button = (name: string) => page.getByRole('button', { name, exact: true });
    await expect(page.getByRole('heading', { name: 'Artifacts' })).toBeVisible({ timeout: 4000 });
    await page.getByRole('searchbox').fill('missing');
    await expect(page.getByText('No matching artifacts.')).toBeVisible();
    await button('Clear filters').click();
    await button('Details').click();
    await button('Edit').click();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      width,
    );
    await page.getByLabel('Name', { exact: true }).fill('verified.json');
    await button('Save').click();
    await expect(page.getByText('verified.json', { exact: true }).first()).toBeVisible();
    await button('Delete').click();
    await button('Delete permanently').click();
    await expect(page.getByText('No artifacts yet. Upload a file to get started.')).toBeVisible();
    await button('Upload file').click();
    await page
      .locator('input[type=file]')
      .setInputFiles({
        name: 'verified.json',
        mimeType: 'application/json',
        buffer: Buffer.from('{}'),
      });
    await expect(button('Details')).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      width,
    );
  });
