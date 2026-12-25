// Traces to: L2-287 AC1, AC5. The real editor with isolated owner responses.
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import type { WorkflowDefinition } from '../projects/tutti/src/app/workflows/workflow';
import { stubApi } from './stub-api';

const card = (id: number, title: string, after: number[]) => ({
  id,
  kind: 'implement' as const,
  prompt: title,
  title,
  after,
  x: 40 + id * 300,
  y: 60,
});
const definition: WorkflowDefinition = {
  title: 'Client gallery',
  cards: [
    card(1, 'Prepare the photos', []),
    card(2, 'Read the shot list', []),
    card(3, 'Suggest titles', [1, 2]),
  ],
};

test('chooses per link whether files are passed, and drops the choice with its link', async ({
  page,
}) => {
  await stubApi(page);
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  const sent: WorkflowDefinition[] = [];
  await page.route('**/api/workflows**', (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/templates/saved'))
      return route.fulfill({ json: { id: 'saved', definition, revision: 1 } });
    if (route.request().method() === 'POST') {
      sent.push(route.request().postDataJSON().definition);
      return route.fulfill({ status: 503, json: { title: 'Try again shortly.' } });
    }
    return route.fulfill({ json: [] });
  });
  await page.goto('/workflows/new?template=saved');
  await page
    .getByRole('button', { name: /Suggest titles/ })
    .first()
    .click();
  const links = page.getByRole('group', { name: 'Runs after' });
  const first = links.getByRole('checkbox', { name: 'Pass its files from step 1' });
  const second = links.getByRole('checkbox', { name: 'Pass its files from step 2' });
  await expect(first).not.toBeChecked();
  await first.check();
  await second.check();
  for (const width of [320, 1280]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(
      width,
    );
  }
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual(
    [],
  );
  await links.getByRole('checkbox', { name: 'Read the shot list' }).uncheck();
  await expect(second).toHaveCount(0);
  await page.getByRole('button', { name: /^Run/ }).first().click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0].cards[2]).toMatchObject({ after: [1], filesFrom: [1] });
});
