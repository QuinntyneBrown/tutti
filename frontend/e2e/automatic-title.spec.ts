// L2-037 AC5–10. Browser model availability varies by device. Control it for repeatable tests.
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('automatic fields survive reload, hide Title and Kind and offer local model setup', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 740 });
  await stubApi(page);
  await page.addInitScript(() => {
    let ready = false;
    Object.defineProperty(window, 'LanguageModel', { value: {
      availability: async () => ready ? 'available' : 'downloadable',
      create: async () => {
        if (!ready && !navigator.userActivation.isActive) throw Error('Setup needs a click');
        ready = true;
        return { prompt: async () => JSON.stringify({ title: 'Export invoices to CSV', kind: 'test' }), destroy() {} };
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
  await expect(dialog.getByRole('switch', { name: 'Enter my own title' })).toHaveCount(0);
  const more = dialog.getByRole('button', { name: 'More options' });
  await expect(more).toHaveAttribute('aria-expanded', 'false');
  await more.press('Enter');
  await expect(dialog.getByRole('combobox', { name: 'Repository address (optional)', exact: true })).toBeVisible();
  await expect(dialog.getByRole('radio', { name: 'review' })).toHaveCount(0);
  await more.press('Space');
  await expect(more).toHaveAttribute('aria-expanded', 'false');
  await expect(title).toHaveCount(0);
  await page.reload();
  await open.click();
  const prompt = dialog.getByRole('textbox', { name: 'Prompt' });
  await expect(dialog.getByRole('radio', { name: 'review' })).toHaveCount(0);
  await expect(prompt).toBeFocused();
  await expect(title).toHaveCount(0);
  await dialog.getByRole('button', { name: 'Set up Prompt API' }).click();
  await expect(dialog.getByText(/Prompt API ready/)).toBeVisible();
  await prompt.fill('Support CSV for filtered invoices.');
  const posted = page.waitForRequest(r => r.method() === 'POST' && r.url().endsWith('/api/jobs'));
  await dialog.getByRole('button', { name: 'Queue job' }).click();
  expect((await posted).postDataJSON()).toMatchObject({ title: 'Export invoices to CSV', kind: 'test', prompt: 'Support CSV for filtered invoices.' });
  await expect(page.getByText('“Export invoices to CSV” · test · Prompt API')).toBeVisible();
});

// L2-040 AC6
test('Settings controls manual titles across jobs in this browser', async ({ page }) => {
  await stubApi(page);
  await page.goto('/settings');
  const toggle = page.getByRole('switch', { name: 'Enter my own title' });
  await expect(toggle).not.toBeChecked();
  await toggle.click();
  await page.getByRole('button', { name: 'Cancel', exact: true }).click();
  await page.getByRole('button', { name: 'Settings for this computer' }).click();
  await expect(toggle).not.toBeChecked();
  await toggle.click();
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page).toHaveURL(/\/jobs$/);
  await page.reload();
  await page.getByRole('button', { name: 'New job' }).click();
  const title = page.getByRole('textbox', { name: 'Title', exact: true });
  await expect(title).toBeFocused();
  await expect(toggle).toHaveCount(0);
  await page.getByRole('button', { name: 'Queue job' }).click();
  await expect(title).toHaveAttribute('aria-invalid', 'true');
  await page.keyboard.press('Escape');
  await page.getByRole('button', { name: 'Settings for this computer' }).click();
  await expect(toggle).toBeChecked();
  await toggle.click();
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page).toHaveURL(/\/jobs$/);
  await page.getByRole('button', { name: 'New job' }).click();
  await expect(page.getByRole('textbox', { name: 'Prompt' })).toBeFocused();
  await expect(title).toHaveCount(0);
});

// L2-040 AC7
test('manual kind persists independently of manual title', async ({ page }) => {
  await stubApi(page);
  await page.goto('/settings');
  const toggle = page.getByRole('switch', { name: 'Choose my own kind' });
  await expect(toggle).not.toBeChecked();
  await toggle.click();
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page).toHaveURL(/\/jobs$/);
  await page.reload();
  await page.getByRole('button', { name: 'New job' }).click();
  const dialog = page.getByRole('dialog', { name: 'New job' });
  await expect(dialog.getByRole('textbox', { name: 'Title', exact: true })).toHaveCount(0);
  const review = dialog.getByRole('radio', { name: 'review' });
  await review.click();
  await expect(review).toBeChecked();
});
