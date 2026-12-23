// Traces to: L2-255 AC1, AC2
import { test, expect } from '@playwright/test';
import { stubApi } from './stub-api';

for (const [id, trigger] of [
  ['g7', 'failure'],
  ['h8', 'either'],
  ['i9', 'success'],
]) {
  test('create a follow-up for ' + trigger, async ({ page }) => {
    await stubApi(page);
    const jobs: Record<string, unknown>[] = [];
    await page.route('**/api/jobs', (route) => {
      if (route.request().method() !== 'POST') return route.fallback();
      jobs.push(route.request().postDataJSON());
      return route.fulfill({ status: 202, json: { jobId: 'new', status: 'Blocked' } });
    });
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto('/jobs/' + id);
    const action = page.getByRole('button', { name: 'Create follow-up' });
    await expect(action).toBeVisible();
    await action.click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toContainText(await page.locator('h1').innerText());
    const submit = dialog.getByRole('button', { name: 'Queue job' });
    await expect(submit).toBeDisabled();
    const select = dialog.getByLabel('Run after', { exact: true });
    await expect(select).toHaveValue('either');
    await select.selectOption(trigger);
    await dialog.getByRole('textbox', { name: /Prompt/ }).fill('Check the result');
    const title = dialog.getByRole('textbox', { name: /Title/ });
    if (await title.count()) await title.fill('Check');
    await submit.click();
    await expect(dialog).toHaveCount(0);
    expect(jobs).toMatchObject([
      { dependsOn: [id], dependencyTrigger: trigger, prompt: 'Check the result' },
    ]);
  });
}

test('a follow-up keeps the ordinary draft separate and preserves input after a failed request', async ({
  page,
}) => {
  await stubApi(page);
  await page.goto('/jobs');
  const dialog = page.getByRole('dialog');
  const prompt = dialog.getByRole('textbox', { name: /Prompt/ });
  const newJob = page.getByRole('button', { name: 'New job', exact: true }).first();
  await newJob.click();
  await prompt.fill('Unrelated draft');
  await dialog.getByRole('button', { name: 'Cancel', exact: true }).click();
  await page
    .getByRole('button', { name: /Add pantry list sync/ })
    .first()
    .click({ timeout: 4000 });
  await page.getByRole('button', { name: 'Create follow-up' }).click();
  await expect(prompt).toHaveValue('');
  await prompt.fill('Review changes');
  await page.route('**/api/jobs', (route) => route.fulfill({ status: 503 }));
  await dialog.getByRole('button', { name: 'Queue job' }).click();
  await expect(dialog).toContainText("wasn't queued");
  await expect(prompt).toHaveValue('Review changes');
  await dialog.getByRole('button', { name: 'Cancel', exact: true }).click();
  await page.goBack();
  await newJob.click();
  await expect(prompt).toHaveValue('Unrelated draft');
});

test('attach separate success and failure tasks to the same running job', async ({ page }) => {
  await stubApi(page);
  const jobs: Record<string, unknown>[] = [];
  await page.route('**/api/jobs', (route) => {
    if (route.request().method() !== 'POST') return route.fallback();
    jobs.push(route.request().postDataJSON());
    return route.fulfill({
      status: 202,
      json: { jobId: 'child' + jobs.length, status: 'Blocked' },
    });
  });
  await page.goto('/jobs/g7');
  const dialog = page.getByRole('dialog');
  for (const trigger of ['success', 'failure']) {
    await page.getByRole('button', { name: 'Create follow-up' }).click();
    await expect(dialog).toContainText('Create two follow-ups');
    await dialog.getByLabel('Run after', { exact: true }).selectOption(trigger);
    const prompt = dialog.getByRole('textbox', { name: /Prompt/ });
    await expect(prompt).toHaveValue('');
    await prompt.fill(trigger === 'success' ? 'Publish results' : 'Diagnose the failure');
    await dialog.getByRole('button', { name: 'Queue job' }).click();
    await expect(dialog).toHaveCount(0);
  }
  expect(jobs).toMatchObject([
    { dependsOn: ['g7'], dependencyTrigger: 'success', prompt: 'Publish results' },
    { dependsOn: ['g7'], dependencyTrigger: 'failure', prompt: 'Diagnose the failure' },
  ]);
});
