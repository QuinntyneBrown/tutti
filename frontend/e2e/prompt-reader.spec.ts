// Traces to: L2-349 AC1–3
import { expect, test } from '@playwright/test';
import { setup, button, prompt } from './workflow-test-setup';

test('read the selected prompt in full screen without changing agent instructions', async ({ page }) => {
  const requests = await setup(page);
  const original = 'Check invoices.\n' + 'x'.repeat(500) + ' <b>literal</b>';
  const explanation = 'This job checks that people can download invoices as CSV files. It compares exported rows with the original invoices, checks column headings and totals, and tests what happens when there are no results. It reports any differences with reproduction steps so the team can fix the export before the release.';
  await page.route('**/api/prompt-explanations/*', route => route.fulfill({ json: explanation }));
  await page.goto('/workflows/new');
  await prompt(page).fill(original);
  const open = button(page, 'Full screen prompt');
  await open.click({timeout: 3500});
  const reader = page.getByRole('dialog', {name: /prompt/i});
  await expect(reader.getByText(explanation)).toBeVisible();
  await expect(reader.locator('pre')).toHaveJSProperty('textContent', original);
  for (const width of [390, 1280]) {
    await page.setViewportSize({width,height:760});
    expect(await reader.boundingBox()).toEqual({x:0,y:0,width,height:760});
    expect(await reader.evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
  }
  await page.keyboard.press('Escape');
  await expect(open).toBeFocused();
  await expect(prompt(page)).toHaveValue(original);
  await open.click();
  await reader.getByRole('button',{name:'Close'}).click();
  await button(page,'Run workflow').click();
  await expect.poll(() => requests.length).toBe(1);
  expect(requests[0].definition.cards[0].prompt).toBe(original);
  expect(JSON.stringify(requests)).not.toContain(explanation);
  await open.click();
  await expect(reader.locator('pre')).toHaveJSProperty('textContent', original);
});

test('L2-349 switches descriptions with the selected job and rejects invalid lengths', async ({ page }) => {
  await setup(page);
  await page.route('**/api/prompt-explanations/*', route => route.fulfill({ json: 'Too short.' }));
  await page.goto('/workflows/new');
  await prompt(page).fill('Check invoice totals');
  await button(page, 'Add job').click();
  await prompt(page).fill('Review the quarterly forecast');
  await button(page, 'Full screen prompt').click();
  const reader = page.getByRole('dialog', { name: 'Job prompt' });
  const text = reader.locator('p');
  await expect(text).toContainText('quarterly forecast');
  expect((await text.innerText()).split(/\s+/)).toHaveLength(50);
  await page.keyboard.press('Escape');
  await page.locator('.workflow-card__face').first().click();
  await button(page, 'Full screen prompt').click();
  await expect(text).toContainText('invoice totals');
  await expect(text).not.toContainText('forecast');
});
