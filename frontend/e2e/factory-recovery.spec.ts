// Traces to: L2-108, L2-109, L2-111
import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { stubApi } from './stub-api';

for (const width of [320, 1280])
  test('verification rejects substituted workers at ' + width, async ({ page }) => {
    await page.setViewportSize({ width, height: 850 });
    await stubApi(page);
    const snapshot = {
      member: true,
      mode: 'connected',
      interfaces: ['Wi-Fi'],
      discovery: 'observed',
      version: '0.1.101',
      at: new Date().toISOString(),
      profiles: [],
      history: { events: [] },
      sync: [],
      computers: ['a', 'b', 'legacy'].map((id) => ({
        id,
        name: 'Worker ' + id,
        free: 1,
        local: id === 'a',
        status: 'online',
        reason: 'ready',
        supportsCheck: id !== 'legacy',
        capabilities: ['agent:codex', 'tool:node'],
        missing: [],
        seen: new Date().toISOString(),
      })),
    };
    await page.route('**/api/diagnostics', (r) => r.fulfill({ json: snapshot }));
    const submissions: string[][] = [];
    await page.route('**/api/diagnostics/verify', (r) => {
      const body = r.request().postDataJSON();
      expect(body.agent).toBe('codex');
      submissions.push(body.nodes);
      return r.fulfill({
        json: body.nodes.map((node: string) => ({
          node,
          jobId: node + submissions.length,
          agent: 'codex',
        })),
      });
    });
    await page.route(/\/api\/jobs\/[ab][12]$/, (r) => {
      const id = r.request().url().split('/').pop()!;
      const node = id === 'b1' ? 'a' : id[0];
      return r.fulfill({
        json: {
          status: 'Succeeded',
          node,
          result: { summary: 'fixture-v1 · 3/3 passed · codex · ' + node },
        },
      });
    });
    await page.goto('/diagnostics');
    await expect(page.getByLabel('Worker legacy')).toBeDisabled();
    await page.getByLabel('Worker a').check();
    await page.getByLabel('Worker b').check();
    await page.getByRole('button', { name: 'Start checks' }).click();
    await expect(page.getByText('Unverified', { exact: true })).toBeVisible();
    await page.getByRole('button', { name: 'Retry unresolved' }).click();
    await expect(page.getByText('Passed', { exact: true })).toHaveCount(2);
    expect(submissions).toEqual([['a', 'b'], ['b']]);
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );
    expect(
      (await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze()).violations.map(
        (v) => v.id,
      ),
    ).toEqual([]);
  });
