// L2-037 AC5–7. Browser model availability varies by device. Control it for repeatable tests.
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('automatic titles survive reload, hide Title and offer local model setup', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 740 });
  await stubApi(page);
  await page.addInitScript(() => {
    let ready = false;
    Object.defineProperty(window, 'LanguageModel', { value: {
      availability: async () => ready ? 'available' : 'downloadable',
      create: async () => {
        if (!ready && !navigator.userActivation.isActive) throw Error('Setup needs a click');
        ready = true;
        return { prompt: async () => 'Export invoices to CSV', destroy() {} };
      },
    } });
  });
  await page.route('**/api/jobs', route => route.request().method() === 'POST'
    ? route.fulfill({ status: 202, json: { jobId: 'new', deduplicated: false } })
    : route.fallback());
  await page.goto('/jobs');
  const open = page.getByRole('button', { name: 'New job' });
  await open.click();
  const dialog = page.getByRole('dialog', { name: 'New job' });
  const title = dialog.getByRole('textbox', { name: 'Title', exact: true });
  await expect(title).toBeVisible();
  await dialog.getByRole('switch', { name: 'Enter my own title' }).click();
  await expect(title).toHaveCount(0);
  await page.reload();
  await open.click();
  const prompt = dialog.getByRole('textbox', { name: 'Prompt' });
  await expect(prompt).toBeFocused();
  await expect(title).toHaveCount(0);
  await dialog.getByRole('button', { name: 'Set up Prompt API' }).click();
  await expect(dialog.getByText(/Prompt API ready/)).toBeVisible();
  await prompt.fill('Support CSV for filtered invoices.');
  const posted = page.waitForRequest(r => r.method() === 'POST' && r.url().endsWith('/api/jobs'));
  await dialog.getByRole('button', { name: 'Queue job' }).click();
  expect((await posted).postDataJSON()).toMatchObject({ title: 'Export invoices to CSV', prompt: 'Support CSV for filtered invoices.' });
  await expect(page.getByText('“Export invoices to CSV” · Prompt API')).toBeVisible();
});
