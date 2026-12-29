// L2-325 AC7
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';
import type { WorkflowDefinition } from '../projects/tutti/src/app/workflows/workflow';

const button = (p: Page, name: string) => p.getByRole('button', { name, exact: true });
const prompt = (p: Page) => p.getByRole('textbox', { name: 'Prompt', exact: true });

test('Runs after waits for a workflow and exposes links and cancellation at phone width', async ({ page }) => {
  await stubApi(page);
  const requests: { definition: WorkflowDefinition }[] = [];
  await page.route('**/api/workflows', route => {
    if (route.request().method() !== 'POST') return route.fulfill({ json: [] });
    const body = route.request().postDataJSON();
    requests.push(body);
    return route.fulfill({ status: 202, json: { ...body, id: 'w2' } });
  });
  await page.setViewportSize({ width: 320, height: 800 });
  const upstream = { id: 'w1', title: 'Check staging', status: 'Paused', kind: 'workflow' };
  await page.route('**/api/workflows?active=true', route => route.fulfill({ json: [upstream] }));
  await page.goto('/workflows/new');
  await prompt(page).fill('Publish results');
  const picker = page.locator('tutti-job-picker input');
  await expect(picker).toBeVisible({ timeout: 3000 });
  await picker.fill('staging');
  await expect(page.getByRole('option', { name: /Check staging/ })).toBeVisible();
  await picker.press('Enter');
  await button(page, 'Run workflow').click();
  await expect(page).toHaveURL(/workflows\/w2$/);
  await expect.poll(() => requests.length).toBe(1);
  expect(requests[0]).toMatchObject({ dependsOnWorkflows: ['w1'] });
  expect(requests[0].definition).not.toHaveProperty('dependsOnWorkflows');
  await page.route('**/api/workflows/w2', route => route.fulfill({ json: {
    ...requests[0], id: 'w2', status: 'Blocked', jobs: [], hasPendingWork: true,
    runsAfter: [upstream], waitingOnIt: [{ kind: 'job', id: 'j1', title: 'Send report', status: 'Blocked' }],
    createdAt: new Date().toISOString(),
  }}));
  await page.reload();
  await expect(page.getByRole('link', { name: /Check staging/ })).toHaveAttribute('href', '/workflows/w1');
  await expect(page.getByRole('link', { name: /Send report/ })).toHaveAttribute('href', '/jobs/j1');
  await button(page, 'Cancel workflow').click();
  await expect(page.getByRole('dialog')).toContainText('Send report');
  await expect(page.evaluate(() => document.documentElement.scrollWidth)).resolves.toBe(320);
});
