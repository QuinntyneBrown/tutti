import { visit } from '../assets/live.mjs';

export default async ({ page, save }) => {
  await visit(page, '/jobs');
  await page.locator('.computers-table__row').first().waitFor();
  await save('computers', page.locator('section.panel').first());
  await save('jobs', page.locator('.job-list__row').first());
};
