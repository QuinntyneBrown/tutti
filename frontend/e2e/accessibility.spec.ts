// Traces to: L2-056 (AC1, AC2, AC4, AC5), L2-063 (AC6, AC7), L2-073 AC8, L2-074 (AC6, AC7), L2-076 (AC7, AC8), L2-077 (AC1, AC4, AC6), L2-078 (AC5). axe-core, the keyboard and reduced motion in the real app in Chromium.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Locator, type Page } from '@playwright/test';
import { TABLET, stubApi } from './stub-api';

interface State {
  name: string;
  url: string;
  options?: Parameters<typeof stubApi>[1];
  ready: (page: Page) => Locator;
  open?: (page: Page) => Promise<void>;
  /** A tab to choose once the page is ready, such as "iPhone and iPad". */
  tab?: string;
}

const STATES: State[] = [
  { name: 'the job board', url: '/jobs', ready: (p) => p.locator('.job-list__row').first() },
  { name: 'the empty job board', url: '/jobs', options: { jobs: [] }, ready: (p) => p.getByText('No jobs yet') },
  // L2-038, L2-063: the job's own page, for a job from the Tutti app and for one a web app sent.
  { name: "a job's page", url: '/jobs/b2', ready: (p) => p.locator('.job-detail__grid') },
  { name: "a client job's page", url: '/jobs/g7', ready: (p) => p.locator('.job-detail__sender') },
  { name: "a job whose output didn't match its schema", url: '/jobs/h8', ready: (p) => p.locator('.schema-check__problems') },
  { name: 'a job sent twice with one key', url: '/jobs/i9', ready: (p) => p.locator('.job-detail__sent-again') },
  { name: 'a job no computer can take', url: '/jobs/n4', ready: (p) => p.locator('.job-detail__waiting') },
  { name: 'a job whose callback was sent', url: '/jobs/c7', ready: (p) => p.locator('.callback-status__attempt') },
  { name: 'a job whose callback is retrying', url: '/jobs/r8', ready: (p) => p.locator('.callback-status__state--retrying') },
  { name: 'a job whose callback failed', url: '/jobs/f8', ready: (p) => p.locator('.callback-status__action') },
  { name: 'a missing job', url: '/jobs/zz', ready: (p) => p.getByRole('heading', { name: 'Job not found' }) },
  { name: 'the job board filtered by sender', url: '/jobs?sender=0f8c1c1e-0000-4000-8000-000000000002', ready: (p) => p.locator('.job-filters__sender') },
  { name: 'the settings drawer', url: '/settings', ready: (p) => p.getByRole('dialog', { name: 'This computer' }) },
  // L2-076 AC8: the Network section with home network access off and on, with no network, and when it can't load.
  { name: 'the Network settings page', url: '/settings/network', ready: (p) => p.getByRole('switch', { name: 'Home-network access' }) },
  { name: 'the Network settings page with home network access on', url: '/settings/network', options: { network: { homeNetwork: true } }, ready: (p) => p.getByText('Harbour Labs 5G can send jobs') },
  { name: 'the Network settings page with a paired tablet and a code', url: '/settings/network', options: { network: { homeNetwork: true }, tablets: { tablets: [{ ...TABLET }], code: { code: '482913', expiresAt: '2099-01-01T00:00:00Z' } } }, ready: (p) => p.getByText('482 913') },
  { name: "the Network settings page when it can't read the tablets", url: '/settings/network', options: { tablets: 'error' }, ready: (p) => p.getByText("Couldn't read the paired tablets.") },
  { name: 'the Network settings page with no network', url: '/settings/network', options: { network: { address: undefined, wifi: undefined } }, ready: (p) => p.getByText('No address yet') },
  { name: "the Network settings page when it can't load", url: '/settings/network', options: { network: 'error' }, ready: (p) => p.getByRole('button', { name: 'Try again' }) },
  // L2-077 AC4, AC6: the Certificate part and each Trust the certificate tab, and a computer without the authority.
  { name: 'the Network settings page on the iPhone and iPad steps', url: '/settings/network', tab: 'iPhone and iPad', ready: (p) => p.getByText('Certificate Trust Settings') },
  { name: 'the Network settings page on the Computers steps', url: '/settings/network', tab: 'Computers', ready: (p) => p.getByRole('button', { name: 'Copy Linux commands' }) },
  { name: 'the Network settings page on the Python command', url: '/settings/network', tab: 'Python', ready: (p) => p.getByRole('button', { name: 'Copy Python code' }) },
  { name: 'the Network settings page with no certificate', url: '/settings/network', options: { network: { certificate: null } }, ready: (p) => p.getByText('No certificate yet.') },
  {
    name: 'the New job dialog',
    url: '/jobs',
    ready: (p) => p.getByRole('dialog', { name: 'New job' }),
    open: (p) => p.getByRole('button', { name: 'New job' }).click(),
  },
  { name: 'the welcome page', url: '/jobs', options: { factory: null }, ready: (p) => p.getByRole('heading', { level: 1 }).first() },
  // L2-059 AC8
  { name: 'the Clients settings page', url: '/settings/clients', ready: (p) => p.locator('tbody tr').first() },
  { name: 'the empty Clients settings page', url: '/settings/clients', options: { clientTokens: [] }, ready: (p) => p.getByText('No clients yet') },
  {
    name: 'the client token dialog',
    url: '/settings/clients',
    ready: (p) => p.getByRole('dialog', { name: 'Token for “Build script”' }),
    open: async (p) => {
      await p.getByRole('button', { name: 'New client' }).first().click();
      await p.getByRole('textbox', { name: 'Name' }).fill('Build script');
      await p.getByRole('button', { name: 'Create token' }).click();
    },
  },
  // L2-061
  {
    name: 'the client drawer',
    url: '/settings/clients',
    ready: (p) => p.getByRole('dialog', { name: 'Release bot' }),
    open: (p) => p.getByRole('button', { name: 'Manage Release bot' }).click(),
  },
  // L2-078: the drawer's Allowed web origins, listed and refusing a path.
  {
    name: 'the client drawer with web origins',
    url: '/settings/clients',
    ready: (p) => p.getByRole('list', { name: 'Allowed origins' }),
    open: (p) => p.getByRole('button', { name: /^Manage Kitchen tablet app/ }).click(),
  },
  {
    name: 'the client drawer refusing an origin',
    url: '/settings/clients',
    ready: (p) => p.getByText('Enter an origin like https://kitchen.local:5173 — scheme and host, no path.'),
    open: async (p) => {
      await p.getByRole('button', { name: 'Manage Release bot' }).click();
      await p.getByLabel('Add origin').fill('kitchen.local/app');
      await p.getByRole('button', { name: 'Add', exact: true }).click();
    },
  },
  {
    name: 'the revoked client drawer',
    url: '/settings/clients',
    ready: (p) => p.getByRole('dialog', { name: 'Old laptop CLI' }),
    open: (p) => p.getByRole('button', { name: 'Manage Old laptop CLI' }).click(),
  },
  {
    name: 'the Revoke client dialog',
    url: '/settings/clients',
    ready: (p) => p.getByRole('dialog', { name: 'Revoke “Release bot”?' }),
    open: async (p) => {
      await p.getByRole('button', { name: 'Manage Release bot' }).click();
      await p.getByRole('button', { name: 'Revoke token' }).click();
    },
  },
];

/** Violations axe rates serious or critical: the ones L2-056 AC1 rules out. */
async function seriousViolations(page: Page) {
  const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']).analyze();
  return results.violations
    .filter((v) => v.impact === 'serious' || v.impact === 'critical')
    .map((v) => `${v.id} (${v.impact}): ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`);
}

test.describe('Accessibility (L2-056)', () => {
  // AC1, AC5 (axe's color-contrast rule measures 4.5:1 and 3:1)
  for (const scheme of ['dark', 'light'] as const) {
    for (const state of STATES) {
      test(`axe finds nothing serious on ${state.name} in the ${scheme} theme`, async ({ page }) => {
        await page.emulateMedia({ colorScheme: scheme });
        await page.setViewportSize({ width: 1280, height: 900 });
        await stubApi(page, state.options);
        await page.goto(state.url);
        if (state.open) {
          await expect(page.getByRole('button', { name: /^New (job|client)$/ }).first()).toBeEnabled();
          await state.open(page);
        }
        if (state.tab) await page.getByRole('tab', { name: state.tab, exact: true }).click();
        await expect(state.ready(page)).toBeVisible();
        expect(await seriousViolations(page)).toEqual([]);
      });
    }
  }

  // AC2
  test.describe('keyboard only', () => {
    test.beforeEach(async ({ page }) => {
      await page.setViewportSize({ width: 1280, height: 900 });
      await stubApi(page);
      await page.goto('/jobs');
      await expect(page.locator('.job-list__row').first()).toBeVisible();
    });

    /** Presses Tab until the focused element matches, failing after `max` presses. */
    async function tabTo(page: Page, matches: (el: Element) => boolean, max = 60) {
      for (let i = 0; i < max; i++) {
        await page.keyboard.press('Tab');
        if (await page.evaluate<boolean>(`(${matches.toString()})(document.activeElement)`)) return;
      }
      throw new Error('Never reached the element with Tab');
    }

    /** The focused element, or its close wrapper, draws a visible focus indicator: an outline or a box shadow. */
    async function expectVisibleFocus(page: Page) {
      const focus = await page.evaluate(() => {
        const el = document.activeElement!;
        const ringed = (e: Element) => {
          const s = getComputedStyle(e);
          return (s.outlineStyle !== 'none' && parseFloat(s.outlineWidth) > 0) || s.boxShadow !== 'none';
        };
        // The ring is on the element, or on a close wrapper that draws it with :focus-within (e.g. TagInput).
        const outlined = (e: Element) => getComputedStyle(e).outlineStyle !== 'none' && parseFloat(getComputedStyle(e).outlineWidth) > 0;
        let visible = ringed(el);
        for (let up = el.parentElement, i = 0; !visible && up && i < 3; up = up.parentElement, i++) visible = outlined(up);
        return { element: `${el.tagName.toLowerCase()}.${el.className}`, visible };
      });
      expect(focus).toEqual({ element: focus.element, visible: true });
    }

    test('the skip link is the first stop and moves focus to the page', async ({ page }) => {
      await page.keyboard.press('Tab');
      const skip = page.getByRole('link', { name: /skip to/i });
      await expect(skip).toBeFocused();
      await expect(skip).toBeVisible();
      await expectVisibleFocus(page);
      await page.keyboard.press('Enter');
      await expect(page.locator('main#main')).toBeFocused();
    });

    // L2-061 AC6: rename and revoke by keyboard; the dialog gives focus back to the drawer, the drawer to the row.
    test('a client can be renamed and revoked by keyboard alone', async ({ page }) => {
      await page.goto('/settings/clients');
      await expect(page.locator('tbody tr').first()).toBeVisible();
      await tabTo(page, (el) => el.getAttribute('aria-label') === 'Manage Release bot');
      await expectVisibleFocus(page);
      await page.keyboard.press('Enter');
      const drawer = page.getByRole('dialog', { name: 'Release bot' });
      await expect(drawer).toBeVisible();

      await tabTo(page, (el) => el.tagName === 'INPUT');
      await page.keyboard.press('ControlOrMeta+a');
      await page.keyboard.type('Release robot');
      await page.keyboard.press('Enter');
      await expect(page.locator('tutti-toast-region').getByText('Changes saved')).toBeVisible();
      await expect(drawer).toBeHidden();
      const manage = page.getByRole('button', { name: 'Manage Release bot' });
      await expect(page.getByRole('button', { name: 'Manage Release robot' }).or(manage)).toBeFocused();

      await page.keyboard.press('Enter');
      const renamed = page.getByRole('dialog', { name: /^Release (ro)?bot$/ });
      await expect(renamed).toBeVisible();
      await tabTo(page, (el) => el.textContent?.trim() === 'Revoke token');
      await expectVisibleFocus(page);
      await page.keyboard.press('Enter');
      const confirm = page.getByRole('dialog', { name: /^Revoke “Release (ro)?bot”\?$/ });
      await expect(confirm).toBeVisible();
      await expect(confirm.getByRole('button', { name: 'Keep token' })).toBeFocused();
      await page.keyboard.press('Escape');
      await expect(confirm).toBeHidden();
      await expect(renamed.getByRole('button', { name: 'Revoke token' })).toBeFocused();

      await page.keyboard.press('Enter');
      await expect(confirm).toBeVisible();
      await page.keyboard.press('Tab');
      await expect(confirm.getByRole('button', { name: 'Revoke token' })).toBeFocused();
      await expectVisibleFocus(page);
      await page.keyboard.press('Enter');
      await expect(page.locator('tutti-toast-region').getByText('Token revoked')).toBeVisible();
      await expect(renamed).toBeHidden();
      await expect(page.locator(':focus')).toHaveAttribute('aria-label', /^Manage Release (ro)?bot$/);
    });

    test('New job opens a dialog that traps focus and gives it back on close', async ({ page }) => {
      await tabTo(page, (el) => el.textContent?.trim() === 'New job' && el.tagName === 'BUTTON');
      await expectVisibleFocus(page);
      await page.keyboard.press('Enter');
      const dialog = page.getByRole('dialog', { name: 'New job' });
      await expect(dialog).toBeVisible();
      // Focus moves into the dialog when it opens (it loads on demand, so poll).
      await expect.poll(() => dialog.evaluate((d) => d.contains(document.activeElement))).toBe(true);
      for (let i = 0; i < 40; i++) {
        await page.keyboard.press('Tab');
        expect(await dialog.evaluate((d) => d.contains(document.activeElement))).toBe(true);
        await expectVisibleFocus(page);
      }
      await page.keyboard.press('Escape');
      await expect(dialog).toBeHidden();
      await expect(page.getByRole('button', { name: 'New job' })).toBeFocused();
    });

    // L2-063 AC7: filtered to Running, a row opens the job's page; Jobs returns to the list, still filtered.
    test("a job row opens the job's page, and Jobs returns to the list as it was", async ({ page }) => {
      await page.goto('/jobs?status=running');
      await expect(page.locator('[role="tab"][aria-selected="true"]')).toContainText('Running');
      await tabTo(page, (el) => el.classList.contains('job-list__row'));
      await expectVisibleFocus(page);
      const title = await page.evaluate(() => document.activeElement!.querySelector('.job-list__title')!.textContent!.trim());
      await page.keyboard.press('Enter');
      await expect(page).toHaveURL(/\/jobs\/[^/?]+\?status=running$/);
      await expect(page.getByRole('heading', { level: 1, name: title })).toBeVisible();
      await expect(page.getByRole('heading', { level: 2, name: 'Live output' })).toBeVisible();
      await expect(page.getByRole('button', { name: 'Cancel job' })).toBeVisible();
      await expect(page.locator('.job-detail__grid dt', { hasText: 'Sent by' })).toBeVisible();

      await tabTo(page, (el) => el.classList.contains('page-layout__back'));
      await expectVisibleFocus(page);
      await page.keyboard.press('Enter');
      await expect(page).toHaveURL(/\/jobs\?status=running$/);
      await expect(page.locator('[role="tab"][aria-selected="true"]')).toContainText('Running');
      await expect(page.locator('.job-list__title', { hasText: title })).toBeVisible();
    });

    // L2-074 AC7: Send callback again from the keyboard: Sending…, then the client's confirmation.
    test('Send callback again works from the keyboard', async ({ page }) => {
      await page.goto('/jobs/f8');
      await expect(page.locator('.callback-status__action')).toBeVisible();
      await tabTo(page, (el) => el.textContent?.trim() === 'Send callback again');
      await expectVisibleFocus(page);
      await page.keyboard.press('Enter');
      await expect(page.locator('.callback-status__action button')).toHaveText('Sending…');
      await expect(page.getByRole('status').filter({ hasText: 'Callback sent.' })).toContainText('nightly-build confirmed it at');
      await expect(page.locator('.callback-status__attempt')).toHaveCount(6);
    });

    // L2-076 AC2, AC7: off until the owner turns it on, from the keyboard; focus stays on the switch.
    test('Home-network access turns on from the keyboard', async ({ page }) => {
      await page.goto('/settings/network');
      const toggle = page.getByRole('switch', { name: 'Home-network access' });
      await expect(toggle).toHaveAttribute('aria-checked', 'false');
      await expect(page.getByText('Only programs on this computer can send jobs. Other devices are refused.')).toBeVisible();
      await tabTo(page, (el) => el.getAttribute('role') === 'switch');
      await expectVisibleFocus(page);
      await page.keyboard.press('Space');
      await expect(page.getByText('Turning on…')).toBeVisible();
      await expect(page.getByText('Saved. Home-network access is on.')).toBeVisible();
      await expect(toggle).toHaveAttribute('aria-checked', 'true');
      await expect(toggle).toBeFocused();
      await expect(page.getByText('Phones, tablets and computers on Harbour Labs 5G can send jobs.')).toBeVisible();
    });

    // L2-078: origins are added with Enter and removed from the keyboard; focus never gets lost.
    test('a client drawer adds an origin with Enter and removes one from the keyboard', async ({ page }) => {
      await page.goto('/settings/clients');
      await page.getByRole('button', { name: 'Manage Release bot' }).click();
      const drawer = page.getByRole('dialog', { name: 'Release bot' });
      await expect(drawer).toBeVisible();
      await tabTo(page, (el) => el.getAttribute('placeholder') === 'https://');
      await expectVisibleFocus(page);
      await page.keyboard.type('https://kitchen.local:5173');
      await page.keyboard.press('Enter');
      await expect(drawer).toBeVisible(); // Enter adds; it does not submit the form
      await expect(drawer.getByRole('list', { name: 'Allowed origins' })).toContainText('https://kitchen.local:5173');
      await expect(page.getByLabel('Add origin')).toHaveValue('');
      await page.keyboard.type('http://192.168.1.40:3000');
      await page.keyboard.press('Enter');

      await page.getByRole('button', { name: 'Remove https://kitchen.local:5173' }).focus();
      await page.keyboard.press('Enter');
      await expect(page.getByRole('button', { name: 'Remove http://192.168.1.40:3000' })).toBeFocused();
      await expect(drawer.getByText('Removed https://kitchen.local:5173')).toBeAttached();
      await page.keyboard.press('Enter');
      await expect(page.getByLabel('Add origin')).toBeFocused();
      await expect(drawer.getByRole('list', { name: 'Allowed origins' })).toHaveCount(0);

      await page.keyboard.type('https://dash.home.local');
      await page.keyboard.press('Enter');
      await drawer.getByRole('button', { name: 'Save changes' }).click();
      await expect(page.getByRole('dialog', { name: 'Release bot' })).toBeHidden();
      await expect(page.locator('tbody tr').filter({ hasText: 'Release bot' })).toContainText('1 web origin');
    });

    // L2-077 AC6: the device and command-line tabs work with the arrow keys; Download certificate from the keyboard.
    test('the Trust the certificate tabs move with the arrow keys, and Download certificate saves tutti-ca.crt', async ({ page }) => {
      await page.goto('/settings/network');
      await expect(page.getByRole('tab', { name: 'Android', exact: true })).toBeVisible();
      await tabTo(page, (el) => el.textContent?.trim() === 'Download certificate');
      await expectVisibleFocus(page);
      const download = page.waitForEvent('download');
      await page.keyboard.press('Enter');
      expect((await download).suggestedFilename()).toBe('tutti-ca.crt');

      await tabTo(page, (el) => el.getAttribute('role') === 'tab' && el.textContent?.trim() === 'Android');
      await expectVisibleFocus(page);
      await page.keyboard.press('ArrowRight');
      const ios = page.getByRole('tab', { name: 'iPhone and iPad' });
      await expect(ios).toBeFocused();
      await expect(ios).toHaveAttribute('aria-selected', 'true');
      await expect(page.getByRole('tabpanel', { name: 'iPhone and iPad' })).toContainText('Certificate Trust Settings');
      await page.keyboard.press('End');
      await expect(page.getByRole('tab', { name: 'Computers' })).toBeFocused();

      await tabTo(page, (el) => el.getAttribute('role') === 'tab' && el.textContent?.trim() === 'curl');
      await page.keyboard.press('ArrowLeft');
      await expect(page.getByRole('tab', { name: 'Python' })).toBeFocused();
      await expect(page.getByRole('tabpanel', { name: 'Python' })).toContainText('verify="tutti-ca.crt"');
      await page.keyboard.press('Tab');
      await expectVisibleFocus(page);
    });

    test('the status tabs move with the arrow keys', async ({ page }) => {
      await tabTo(page, (el) => el.getAttribute('role') === 'tab');
      await expectVisibleFocus(page);
      const first = await page.evaluate(() => document.activeElement!.textContent!.trim());
      await page.keyboard.press('ArrowRight');
      const next = page.locator('[role="tab"]:focus');
      await expect(next).toHaveAttribute('aria-selected', 'true');
      expect((await next.textContent())!.trim()).not.toBe(first);
    });
  });

  // AC4
  test('with reduced motion nothing animates for longer than a frame', async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.setViewportSize({ width: 1280, height: 900 });
    await stubApi(page);
    await page.goto('/jobs/b2');
    await expect(page.locator('.job-detail__grid')).toBeVisible();
    const long = await page.evaluate(() =>
      document
        .getAnimations()
        .map((a) => a.effect?.getComputedTiming())
        .filter((t) => t && (t.endTime === Infinity || Number(t.endTime) > 16)).length,
    );
    expect(long).toBe(0);
  });
});
