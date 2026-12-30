import { type Page } from '@playwright/test';
import { stubApi } from './stub-api';
import type { WorkflowDefinition, WorkflowRun } from '../projects/tutti/src/app/workflows/workflow';

export async function setup(page: Page) {
  await stubApi(page);
  const requests: { id: string; definition: WorkflowDefinition }[] = [];
  let run: WorkflowRun | undefined;
  await page.route('**/api/workflows**', (route) => {
    if (route.request().url().endsWith('/artifacts')) return route.fulfill({ json: [] });
    const req = route.request();
    if (req.method() === 'POST') {
      const body = req.postDataJSON();
      requests.push(body);
      run = {
        ...body,
        createdAt: new Date().toISOString(),
        status: 'Running',
        jobs: body.definition.cards.map((c: { id: number }, i: number) => ({
          cardId: c.id,
          jobId: 'a' + i,
          status: i ? 'Blocked' : 'Running',
        })),
      };
      return route.fulfill({ status: 202, json: run });
    }
    return route.fulfill({
      json: /\/workflows(\/(templates|loops|[^/]+\/notices))?$/.test(req.url()) ? [] : (run ?? {}),
    });
  });
  return requests;
}

export const button = (p: Page, name: string) => p.getByRole('button', { name, exact: true });
export const prompt = (p: Page) => p.getByRole('textbox', { name: 'Prompt', exact: true });
