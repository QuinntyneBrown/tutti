// L2-040 AC5
import { expect, test } from '@playwright/test';
import { stubApi } from './stub-api';

test('agent priority supports dragging and keyboard moves before Save', async ({ page }) => {
  await stubApi(page);
  await page.route('**/api/node/settings', route => route.fulfill({ json: {
    name: 'Studio', slots: 1, accepting: true, kinds: ['implement'], labels: [],
    agents: ['codex', 'claude', 'agy', 'copilot'].map(name => ({ name })),
  } }));
  await page.goto('/settings');
  const rows = page.locator('.settings__agent');
  const names = page.locator('.agent-priority__name');
  await expect(names.first()).toHaveText('1. codex');
  await rows.nth(1).evaluate(el => el.scrollIntoView({ block: 'center' }));
  const grip = page.locator('.agent-priority__handle').first();
  await grip.hover();
  const start = (await grip.boundingBox())!;
  const target = (await rows.nth(1).boundingBox())!;
  await page.mouse.down();
  await page.mouse.move(start.x + start.width / 2, target.y + target.height / 2, { steps: 20 });
  await page.mouse.up();
  await expect(names.first()).toHaveText('1. claude');
  await page.setViewportSize({ width: 320, height: 720 });
  const up = page.getByRole('button', { name: 'Move codex up' });
  await up.press('Enter');
  await expect(names.first()).toHaveText('1. codex');
  await expect(up).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Move codex down' })).toBeFocused();
  await expect(page.getByRole('button', { name: 'Move copilot down' })).toBeDisabled();
  expect(await rows.first().evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
});
