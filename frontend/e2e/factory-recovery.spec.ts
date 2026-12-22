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

test('a returning direct-only worker retains its selection and requires local consent', async ({
  page,
}) => {
  await stubApi(page);
  const writes: string[] = [];
  let phase = 'paused';
  await page.route('**/api/diagnostics**', (route) => {
    if (route.request().method() !== 'GET') writes.push(route.request().url());
    if (phase === 'stale') return route.fulfill({ status: 503 });
    return route.fulfill({
      json: {
        member: true,
        mode: 'connected',
        interfaces: ['Wi-Fi'],
        discovery: 'observed',
        at: new Date().toISOString(),
        profiles: [],
        history: { events: [] },
        sync: [],
        computers:
          phase === 'gone'
            ? []
            : [
                {
                  id: 'm5',
                  name: 'M5',
                  status: 'online',
                  reason: phase,
                  accepting: phase !== 'paused',
                  free: 1,
                  version: '0.1.101',
                  supportsCheck: true,
                  path: { reason: 'direct-only' },
                  capabilities: ['agent:codex', 'tool:node'],
                  missing: [],
                },
              ],
      },
    });
  });
  await page.clock.install();
  await page.goto('/diagnostics');
  await expect(page.getByText(/enable Accept jobs/i)).toBeVisible({ timeout: 2000 });
  await expect(page.getByText(/Direct replies work/).first()).toBeVisible();
  await page.getByLabel('M5').check();
  const start = page.getByRole('button', { name: 'Start checks' });
  phase = 'stale';
  await page.clock.fastForward(5100);
  await expect(page.getByText(/readings may be stale/)).toBeVisible();
  await expect(start).toBeDisabled();
  phase = 'gone';
  await page.clock.fastForward(5100);
  await expect(page.getByText(/selected computer is unavailable/)).toBeVisible();
  await expect(start).toBeDisabled();
  phase = 'ready';
  await page.clock.fastForward(5100);
  await expect(page.getByLabel('M5')).toBeChecked();
  await expect(page.getByText(/enable Accept jobs/i)).toHaveCount(0);
  await expect(start).toBeEnabled();
  expect(writes).toEqual([]);
});

for (const width of [320, 1728]) {
  test(
    'Troubleshoot has one header and returns to the Jobs toolbar at ' + width,
    async ({ page }) => {
      await page.setViewportSize({ width, height: 540 });
      await stubApi(page);
      await page.route(/\/api\/diagnostics(?:\?.*)?$/, (r) => r.fulfill({ status: 503 }));
      const query = width === 320 ? '?jobId=0f8c1c1e-0000-4000-8000-000000000001' : '';
      await page.goto('/diagnostics' + query);
      await expect(page.getByRole('heading', { name: 'Troubleshoot' })).toBeVisible();
      const banner = page.getByRole('banner');
      await expect(banner).toHaveCount(1, { timeout: 2000 });
      await expect(banner.getByText('Studio')).toBeVisible();
      await expect(page.locator('tutti-theme-toggle')).toHaveCount(1);
      await expect(page.locator('tutti-app-frame')).not.toHaveClass(/app--fixed/);
      await banner.getByRole('link', { name: 'Jobs' }).click();
      await expect(page).toHaveURL(/\/jobs$/);
      await expect(banner.getByRole('button', { name: 'New job' })).toBeVisible();
      await expect(banner).toHaveCount(1);
    },
  );
}
