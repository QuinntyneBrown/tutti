// Traces to: L2-263 (AC2, AC3, AC4, AC6), L2-040, L2-056
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Locator, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

class SettingsTimeoutPage {
  constructor(private readonly page: Page) {}

  async open(agents: { name: string; defaultModel?: string | null; timeoutSeconds?: number | null }[]) {
    const savedBodies: unknown[] = [];
    await stubApi(this.page);
    await this.page.route('**/api/node/settings', async (route) => {
      if (route.request().method() === 'PUT') {
        const body = route.request().postDataJSON();
        savedBodies.push(body);
        await route.fulfill({ json: { name: 'Studio', slots: 1, accepting: true, labels: [], ...body } });
        return;
      }
      await route.fulfill({
        json: {
          name: 'Studio',
          slots: 1,
          accepting: true,

          labels: [],
          agents,
        },
      });
    });
    await this.page.goto('/settings');
    await expect(this.page.getByRole('dialog', { name: 'This computer' })).toBeVisible();
    for (const agent of agents) await this.page.getByLabel('Advanced settings for ' + agent.name).click();
    return savedBodies;
  }

  agentGroup(name: string): Locator {
    return this.page.getByRole('group', { name, exact: true });
  }

  timeoutSwitch(name: string): Locator {
    return this.page.getByRole('switch', { name: `Stop ${name} after a time limit`, exact: true });
  }

  timeoutInput(name: string): Locator {
    return this.agentGroup(name).getByLabel('Timeout (seconds)');
  }

  async save() {
    await this.page.getByRole('button', { name: 'Save', exact: true }).click();
  }
}

test('agent run timeout is off by default, configurable in Settings, and validated per agent', async ({ page }) => {
  const settings = new SettingsTimeoutPage(page);
  const saved = await settings.open([
    { name: 'codex', timeoutSeconds: null },
    { name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null },
    { name: 'agy', timeoutSeconds: null },
    { name: 'copilot', timeoutSeconds: null },
  ]);

  // Default off: switches start unchecked and no timeout input is shown.
  for (const name of ['codex', 'claude', 'agy', 'copilot']) {
    await expect(settings.timeoutSwitch(name)).toHaveAttribute('aria-checked', 'false');
    await expect(settings.timeoutInput(name)).toHaveCount(0);
  }

  // Turning on via keyboard prefills 1800 seconds (30 minutes).
  await settings.timeoutSwitch('codex').focus();
  await page.keyboard.press('Space');
  await expect(settings.timeoutSwitch('codex')).toHaveAttribute('aria-checked', 'true');
  await expect(settings.timeoutInput('codex')).toHaveValue('1800');

  // Invalid timeout marks only codex's field and blocks Save.
  await settings.timeoutInput('codex').fill('30');
  await settings.save();
  expect(saved).toHaveLength(0);
  await expect(settings.timeoutInput('codex')).toBeFocused();
  await expect(settings.agentGroup('codex')).toContainText('Enter a whole number of seconds from 60 to 14,400.');

  // Valid edit saves timeoutSeconds: 900 for codex and null for others.
  await settings.timeoutInput('codex').fill('900');
  await settings.save();
  await expect(page).toHaveURL(/\/jobs$/);
  expect(saved).toHaveLength(1);
  expect((saved[0] as { agents: unknown[] }).agents).toEqual([
    { name: 'codex', defaultModel: null, timeoutSeconds: 900 },
    { name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null },
    { name: 'agy', defaultModel: null, timeoutSeconds: null },
    { name: 'copilot', defaultModel: null, timeoutSeconds: null },
  ]);
});

test('turning an enabled timeout off clears it to null and passes responsive and WCAG AA checks', async ({ page }) => {
  const settings = new SettingsTimeoutPage(page);
  const saved = await settings.open([
    { name: 'codex', timeoutSeconds: 1800 },
    { name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null },
  ]);

  await expect(settings.timeoutSwitch('codex')).toHaveAttribute('aria-checked', 'true');
  await expect(settings.timeoutInput('codex')).toHaveValue('1800');

  for (const theme of ['light', 'dark'] as const) {
    await page.evaluate((t) => {
      document.documentElement.dataset['theme'] = t;
    }, theme);
    for (const width of [320, 1280]) {
      await page.setViewportSize({ width, height: 900 });
      const overflow = await page.evaluate(() => {
        const body = document.querySelector('.drawer__body');
        return {
          doc: document.documentElement.scrollWidth > document.documentElement.clientWidth,
          body: body ? body.scrollWidth > body.clientWidth : false,
        };
      });
      expect(overflow, `overflow in ${theme} at ${width}px`).toEqual({ doc: false, body: false });
      const results = await new AxeBuilder({ page })
        .include('[role="dialog"]')
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'])
        .analyze();
      const serious = results.violations.filter((v) => v.impact === 'serious' || v.impact === 'critical');
      expect(serious, `axe violations in ${theme} at ${width}px`).toEqual([]);
    }
  }

  await settings.timeoutSwitch('codex').click();
  await expect(settings.timeoutSwitch('codex')).toHaveAttribute('aria-checked', 'false');
  await expect(settings.timeoutInput('codex')).toHaveCount(0);
  await settings.save();
  await expect(page).toHaveURL(/\/jobs$/);
  expect((saved[0] as { agents: unknown[] }).agents).toEqual([
    { name: 'codex', defaultModel: null, timeoutSeconds: null },
    { name: 'claude', defaultModel: 'sonnet', timeoutSeconds: null },
  ]);
});
