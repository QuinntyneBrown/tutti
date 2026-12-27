// Traces to: L2-295, L2-296. The overview of the Workflows page, and finding a workflow from the keyboard.
import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { WorkflowsPage } from './pages/workflows-page';

test.use({ timezoneId: 'America/Toronto', locale: 'en-US' });

// L2-295 AC1, AC2, AC4, AC5, AC6
test('the page opens on what needs the owner, runs and just finished', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open();
  await expect(ui.tab('Overview')).toHaveAttribute('aria-selected', 'true');
  const needs = ui.section('Needs you');
  await expect(needs.getByRole('listitem')).toHaveCount(2);
  await expect(needs.getByRole('listitem').first()).toContainText('Waiting at “Approve the configuration”');
  await expect(needs.getByRole('link', { name: 'Open step: Staging release' })).toHaveAttribute('href', '/workflows/r2');
  await expect(needs.getByRole('listitem').last()).toContainText('Failed at “Collect references” · Timed out');
  await expect(needs.getByRole('link', { name: 'See what failed: Visual research' })).toHaveAttribute('href', '/workflows/r4');

  const running = ui.section('Running now');
  await expect(running.getByRole('listitem')).toHaveCount(1);
  await expect(running.getByRole('progressbar', { name: '1 of 3 jobs' })).toBeVisible();
  await expect(running).toContainText('24 min');

  const finished = ui.section('Finished in the last 24 hours');
  await expect(finished.getByRole('listitem')).toHaveCount(2);
  await expect(finished.getByRole('listitem').first()).toContainText('Invoice export');
  await expect(finished.getByRole('listitem').first()).toContainText('Today, 6:22 AM');
  await expect(finished.getByRole('listitem').last()).toContainText('Completed with gaps');

  await expect(ui.section('Start again').getByRole('link', { name: 'Invoice export' })).toHaveAttribute('href', '/workflows/new?template=t1');
  await expect(ui.section('Coming up').getByRole('listitem').first()).toContainText('Weekly price refresh');
  await expect(ui.section('Coming up')).toContainText('Tomorrow, 1:00 AM · Every day');

  await finished.getByRole('button', { name: 'All runs' }).click();
  await expect(page).toHaveURL(/tab=runs$/);
  await expect(ui.tab('Runs')).toBeFocused();
  await page.goBack();
  await expect(page.getByRole('heading', { name: /^Needs you/ })).toBeVisible();
});

// L2-295 AC2, AC3, AC7
test('a failure can be dismissed, and more than five are shortened', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  ui.runs = [2, 3, 4, 5, 6, 7].map((n) => ({ ...ui.runs[3], id: 'f' + n, title: 'Harbour · Study ' + n, templateId: 'x' + n }));
  await ui.open();
  const needs = ui.section('Needs you');
  await expect(needs.getByRole('listitem')).toHaveCount(5);
  ui.broken.add('/workflows/f2/dismiss');
  await needs.getByRole('button', { name: 'Dismiss: Study 2' }).click();
  await expect(needs.getByRole('alert')).toContainText('Couldn’t dismiss');
  await expect(needs.getByRole('listitem')).toHaveCount(5);
  ui.broken.clear();
  await needs.getByRole('button', { name: 'Dismiss: Study 2' }).click();
  await expect(needs.getByRole('alert')).toHaveCount(0);
  await expect(needs).not.toContainText('Study 2');
  await expect(page.getByRole('heading', { name: 'Needs you 5' })).toBeFocused();
  expect(ui.writes).toEqual(['POST /workflows/f2/dismiss']);

  await needs.getByRole('button', { name: 'Dismiss: Study 3' }).click();
  await expect(page.getByRole('heading', { name: 'Needs you 4' })).toBeVisible();
  await ui.open('?tab=runs');
  await expect(ui.filter('Needs you')).toContainText('4');
  await expect(ui.filter('Failed')).toContainText('6');
});

test('more than five things that need the owner lead to all of them', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  ui.runs = [2, 3, 4, 5, 6, 7].map((n) => ({ ...ui.runs[3], id: 'f' + n, title: 'Harbour · Study ' + n, templateId: 'x' + n }));
  await ui.open();
  await ui.section('Needs you').getByRole('button', { name: 'Show all 6' }).click();
  await expect(page).toHaveURL(/tab=runs&show=needs$/);
  await expect(ui.rows).toHaveCount(6);
});

// L2-295 AC2, AC5, AC6, AC7
test('sections say when they are empty or could not be loaded', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  ui.runs = [];
  ui.templates = [];
  ui.broken.add('/schedules');
  ui.loops = [];
  await ui.open();
  await expect(page.getByText('Nothing needs you.')).toBeVisible();
  await expect(page.getByText('Nothing is running.')).toBeVisible();
  await expect(page.getByText('Nothing finished.')).toBeVisible();
  await expect(page.getByText('No templates yet.')).toBeVisible();
  await expect(ui.section('Coming up').getByRole('alert')).toContainText('Couldn’t load schedules');
  ui.broken.clear();
  await ui.section('Coming up').getByRole('button', { name: 'Try again' }).click();
  await expect(ui.section('Coming up')).toContainText('Weekly price refresh');
});

// L2-296 AC1, AC2, AC3, AC4, AC5
test('find or start opens a template or run from the keyboard', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open('?tab=schedules');
  await page.getByRole('button', { name: 'Stop Network check' }).click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await page.keyboard.press('ControlOrMeta+k');
  await expect(page.getByRole('dialog')).toHaveCount(1);
  await page.keyboard.press('Escape');
  await expect(page.getByRole('button', { name: 'Stop Network check' })).toBeFocused();

  await ui.tab('Schedules').focus();
  await page.keyboard.press('ControlOrMeta+k');
  const dialog = page.getByRole('dialog', { name: 'Find or start a workflow' });
  const search = dialog.getByRole('searchbox', { name: 'Search templates and runs' });
  await expect(search).toBeFocused();
  await expect(dialog.getByRole('list', { name: 'Templates' }).getByRole('link')).toHaveCount(2);
  await expect(dialog.getByRole('list', { name: 'Recent runs' }).getByRole('link')).toHaveCount(5);
  await page.keyboard.press('Escape');
  await expect(ui.tab('Schedules')).toBeFocused();

  await page.getByRole('button', { name: /^Find or start/ }).click();
  await search.fill('harbour gal');
  await expect(dialog.getByRole('status')).toHaveText('2 results');
  await search.press('ArrowDown');
  const found = dialog.getByRole('list', { name: 'Recent runs' }).getByRole('link');
  await expect(found.first()).toBeFocused();
  await page.keyboard.press('ArrowDown');
  await expect(found.last()).toBeFocused();
  await page.keyboard.press('ArrowUp');
  await page.keyboard.press('ArrowUp');
  await expect(search).toBeFocused();
  await search.fill('payroll');
  await expect(dialog).toContainText('Nothing matches “payroll”.');
  await search.press('Enter');
  await expect(dialog).toBeVisible();
  await search.fill('VISUAL');
  await search.press('Enter');
  await expect(page).toHaveURL(/\/workflows\/new\?template=t2$/);
});

// L2-296 AC1, AC4
test('new workflow offers a blank one and an upload', async ({ page }) => {
  const ui = await new WorkflowsPage(page).setup();
  await ui.open();
  await page.getByRole('button', { name: 'New workflow' }).click();
  await expect(page.getByRole('button', { name: 'Upload workflow' })).toBeVisible();
  await page.getByRole('link', { name: 'Blank workflow' }).click();
  await expect(page).toHaveURL(/\/workflows\/new$/);
});

// L2-295 AC8, L2-296 AC6
for (const theme of ['light', 'dark'] as const)
  test(`the overview and the dialog fit from 320 px and pass axe in ${theme}`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    const ui = await new WorkflowsPage(page).setup();
    ui.runs = [{ ...ui.runs[3], id: 'long', title: 'Harbour · ' + 'LongName'.repeat(14), templateId: 'long' }, ...ui.runs];
    for (const width of [320, 1280]) {
      await page.setViewportSize({ width, height: 800 });
      await ui.open();
      await expect(ui.section('Coming up').getByRole('listitem')).toHaveCount(2);
      const check = async () => {
        expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
        const axe = await new AxeBuilder({ page }).analyze();
        expect(axe.violations.filter((v) => ['serious', 'critical'].includes(v.impact ?? ''))).toEqual([]);
      };
      await check();
      await page.keyboard.press('ControlOrMeta+k');
      const dialog = page.getByRole('dialog');
      await expect(dialog).toBeVisible();
      expect(await dialog.evaluate((el) => el.scrollWidth <= el.clientWidth)).toBe(true);
      await check();
    }
  });
