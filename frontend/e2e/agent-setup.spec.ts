// Traces to: L2-352
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { NODE } from '../projects/tutti/src/app/testing/fixtures';
import { stubApi } from './stub-api';

test('guidance follows the selected agent and leaves accounts outside Tutti', async ({ page }) => {
  await stubApi(page);
  const agents = [
    { name: 'codex', installed: true, readiness: 'ready', setupProvider: 'codex' },
    { name: 'claude', installed: false, reason: 'signed-out', setupProvider: 'claude' },
    { name: 'agy', installed: false, reason: 'not-found', setupProvider: 'agy' },
    { name: 'copilot', installed: true, readiness: 'unknown', setupProvider: 'copilot' },
    { name: 'local', installed: true, readiness: 'unknown' },
  ];
  await page.route('**/api/node', route => route.fulfill({ json: { ...NODE, agents } }));
  await page.route('**/api/node/settings', route => route.fulfill({
    json: { name: NODE.name, slots: 1, accepting: false, labels: [], agents },
  }));
  await page.goto('/settings');
  const drawer = page.getByRole('dialog', { name: 'This computer' });
  await expect(drawer.locator('.agent-check__status')).toHaveText([
    'Ready', 'Signed out', 'Not found', 'Installed · account unverified', 'Installed · account unverified',
  ]);
  await expect(drawer.locator('.settings__advanced[open]')).toHaveCount(0);
  for (const { name, setupProvider } of agents) {
    await drawer.getByLabel('Setup details for ' + name).press('Enter');
    const help = drawer.locator('.settings__guide[open]');
    await expect(help).toHaveCount(1);
    await expect(help).toContainText(NODE.name);
    if (setupProvider) await expect(help.getByRole('link')).toHaveAttribute('href', /^https:\/\//);
    else await expect(help.getByRole('link')).toHaveCount(0);
  }
  await drawer.getByLabel('Setup details for claude').press('Enter');
  await expect(drawer.locator('.settings__guide[open]')).toContainText('in the agent itself');
  for (const width of [320, 1280]) {
    await page.setViewportSize({ width, height: 900 });
    for (const theme of ['light', 'dark']) {
      await page.evaluate(t => document.documentElement.dataset['theme'] = t, theme);
      expect(await drawer.locator('.drawer__body').evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
      const results = await new AxeBuilder({ page }).include('[role="dialog"]').analyze();
      expect(results.violations.filter(v => v.impact === 'serious' || v.impact === 'critical')).toEqual([]);
    }
  }
});
