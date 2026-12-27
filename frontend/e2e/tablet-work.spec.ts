// Traces to: L2-297 AC6, L2-299, L2-300, L2-301. Jobs and workflows in tablet mode, by touch alone.
import { expect, test } from '@playwright/test';
import { TabletPage } from './pages/tablet-page';

test.use({ timezoneId: 'America/Toronto', locale: 'en-US', viewport: { width: 1280, height: 800 }, hasTouch: true });

// L2-304 AC4: a paired tablet can do all of this.
test.afterEach(() => expect([...TabletPage.refused]).toEqual([]));

// L2-299 AC1
test('jobs are found by what they are doing', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  for (let n = 0; n < 9; n++) ui.jobs.push({ ...ui.jobs[6], jobId: 'd' + n, title: 'Older job ' + n });
  await ui.open('/jobs');
  await expect(ui.option('Running 2')).toBeChecked();
  await expect(ui.link(/./)).toHaveCount(2);
  await ui.option('Waiting 2').tap();
  await expect(ui.link(/Write release notes/)).toContainText('Every computer is busy.');
  await expect(ui.link(/Test the export/)).toContainText('Waits for 1 job');
  await expect(page).toHaveURL(/show=waiting$/);
  await ui.option(/^Done/).tap();
  await expect(ui.link(/./)).toHaveCount(8);
  await ui.button('Show more').tap();
  await expect(ui.link(/./)).toHaveCount(10);
  await ui.link(/Design CSV/).tap();
  await expect(ui.title).toHaveText('Design CSV invoice export');
  await ui.link('Jobs').tap();
  await expect(ui.option(/^Done/)).toBeChecked();
});

// L2-299 AC2, AC3
test('a running job shows its last output and is cancelled after a question', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/jobs/j1');
  await expect(page.getByRole('main')).toContainText('Running');
  await expect(page.getByRole('main')).toContainText('Passed! 128 tests');
  await ui.button('Show all output').tap();
  await expect(page.getByRole('list', { name: 'Agent output' })).toContainText('Cloning harbourlabs/ledger-api');
  await ui.button('Cancel job').tap();
  await expect(ui.dialog.getByRole('button', { name: 'Keep running' })).toBeFocused();
  expect(ui.writes).toEqual([]);
  await ui.dialog.getByRole('button', { name: 'Cancel job' }).tap();
  await expect(page.getByRole('main')).toContainText('Cancelled');
  await expect(ui.button('Try again')).toBeVisible();
});

// L2-299 AC4, AC5
test('a failed job is read aloud and tried again', async ({ page }) => {
  await page.addInitScript(() => {
    const spoken: string[] = [];
    Object.assign(window, { spoken });
    Object.defineProperty(window, 'speechSynthesis', {
      value: { speak: (u: { text: string }) => spoken.push(u.text), cancel: () => spoken.push('(stop)'), getVoices: () => [] },
    });
  });
  const spoken = () => page.evaluate(() => (window as unknown as { spoken: string[] }).spoken.join(' '));
  const ui = await new TabletPage(page).setup();
  await ui.open('/jobs/j5');
  await expect(page.getByRole('main')).toContainText('two of 128 tests failed');
  await ui.button('Read aloud').tap();
  expect(await spoken()).toContain('The review stopped because two of 128 tests failed.');
  await expect(ui.button('Stop reading')).toBeVisible();
  ui.broken.add('/jobs/j5/retry');
  await ui.button('Try again').tap();
  await expect(page.getByRole('alert')).toContainText('wasn’t tried again');
  ui.broken.clear();
  await ui.button('Try again').tap();
  await expect(page).toHaveURL(/\/tablet\/jobs\/n2$/);
  expect(await spoken()).toMatch(/\(stop\)$/);
});

// L2-299 AC6
test('a job that is gone or unreadable says so', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/jobs/z404');
  await expect(ui.title).toHaveText('Job not found');
  ui.broken.add('/jobs/j1');
  await ui.open('/jobs/j1');
  await expect(ui.title).toHaveText('Couldn’t load the job');
  ui.broken.clear();
  await ui.button('Try again').tap();
  await expect(ui.title).toHaveText('Implement CSV invoice export endpoint');
});

/** A browser that hears what the test says. */
const ears = () => {
  const all: { onresult?: (e: unknown) => void; onend?: () => void; onerror?: (e: unknown) => void }[] = [];
  class SpeechRecognition {
    constructor() {
      all.push(this);
    }
    start() {}
    stop() {
      (this as (typeof all)[0]).onend?.();
    }
    abort() {}
  }
  Object.assign(window, {
    SpeechRecognition, webkitSpeechRecognition: SpeechRecognition,
    say: (text: string) => all.at(-1)!.onresult!({ results: [[{ transcript: text }]] }),
    refuse: () => all.at(-1)!.onerror!({ error: 'not-allowed' }),
  });
};
type Ears = { say(text: string): void; refuse(): void };

// L2-300 AC1, AC2, AC3, AC6
test('a job is spoken and started', async ({ page }) => {
  await page.addInitScript(ears);
  const ui = await new TabletPage(page).setup();
  await ui.open('/new');
  await expect(page.getByRole('main')).toContainText('may send the audio to a speech service');
  const text = page.getByRole('textbox', { name: 'What should it do?' });
  await text.fill('Fix the export.');
  await ui.button('Speak').tap();
  await page.evaluate(() => (window as unknown as Ears).say('Then test'));
  await page.evaluate(() => (window as unknown as Ears).say('Then test it on a phone'));
  await expect(text).toHaveValue('Fix the export. Then test it on a phone');
  await ui.button('Stop').tap();
  await ui.button('Speak').tap();
  await page.evaluate(() => (window as unknown as Ears).refuse());
  await expect(page.getByRole('alert')).toContainText('microphone is blocked');
  await expect(text).toHaveValue('Fix the export. Then test it on a phone');
  await ui.option('ledger-api').tap();
  await ui.button('Start job').dblclick();
  await expect(page).toHaveURL(/\/tablet\/jobs\/n1$/);
  const sent = ui.sent('POST /jobs');
  expect(sent).toHaveLength(1);
  expect(sent[0]).toMatchObject({
    prompt: 'Fix the export. Then test it on a phone', title: 'Fix the export. Then test it on a phone', kind: 'implement',
    repository: { url: 'git@github.com:harbourlabs/ledger-api.git', ref: 'main' },
  });
  await ui.place('New job').tap();
  await expect(text).toHaveValue('');
});

// L2-300 AC4, AC5
test('an earlier job is copied, and a refused one keeps its text', async ({ page }) => {
  await page.addInitScript(() => {
    delete (window as { webkitSpeechRecognition?: unknown }).webkitSpeechRecognition;
    delete (window as { SpeechRecognition?: unknown }).SpeechRecognition;
  });
  const ui = await new TabletPage(page).setup();
  await ui.open('/new');
  await expect(ui.button('Speak')).toHaveCount(0);
  await ui.button('Start job').tap();
  await expect(page.getByRole('alert')).toContainText('Say or type what the job should do.');
  expect(ui.writes).toEqual([]);
  await ui.button(/Design CSV invoice export/).tap();
  const text = page.getByRole('textbox', { name: 'What should it do?' });
  await expect(text).toHaveValue('Do this: Design CSV invoice export');
  await expect(ui.option('ledger-api')).toBeChecked();
  expect(ui.writes).toEqual([]);
  ui.broken.add('/jobs');
  await ui.button('Start job').tap();
  await expect(page.getByRole('alert')).toContainText('Couldn’t start the job');
  ui.broken.clear();
  await ui.place('Now').tap();
  await ui.place('New job').tap();
  await expect(text).toHaveValue('Do this: Design CSV invoice export');
});

// L2-301 AC1, AC2, AC4
test('a paused workflow is approved', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await page.route('**/api/workflows/r2/pauses/2', (route) => route.fulfill({ json: { status: 'Paused', round: 0, files: [] } }));
  await ui.open('/workflows');
  await expect(ui.option('Needs you 2')).toBeChecked();
  await ui.link(/Staging release/).tap();
  await expect(page.getByRole('main')).toContainText('Check that staging points to the test database.');
  await expect(page.getByRole('main')).toContainText('5 of 8 jobs');
  await ui.button('Approve').tap();
  await expect(ui.button('Approve')).toHaveCount(0);
  await expect(page.getByRole('main')).toContainText('Running');
  expect(ui.sent('POST /workflows/r2/pauses/2/decide')).toMatchObject([{ approve: true }]);
  await ui.link(/Build the release/).tap();
  await expect(page).toHaveURL(/\/tablet\/jobs\/j7$/);
});

// L2-301 AC3
test('a failed workflow can be resumed or put aside', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/workflows/r4');
  await expect(page.getByRole('main')).toContainText('Failed at Collect references.');
  await expect(ui.button('Resume run')).toBeVisible();
  await ui.button('Dismiss').tap();
  await expect(page).toHaveURL(/\/tablet\/workflows/);
  await expect(ui.option('Needs you 1')).toBeVisible();
  expect(ui.sent('POST /workflows/r4/dismiss')).toHaveLength(1);
});

// L2-301 AC5
test('a saved workflow starts after a question, with its inputs', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open('/workflows');
  await ui.option(/^Start/).tap();
  await expect(page).toHaveURL(/show=start$/);
  await ui.button(/Deploy watch/).tap();
  await expect(page.getByRole('alert')).toContainText('has a loop');
  await ui.button(/Invoice export/).tap();
  await expect(ui.dialog).toContainText('Start “Invoice export”?');
  expect(ui.writes).toEqual([]);
  ui.broken.add('/workflows');
  await ui.dialog.getByRole('button', { name: 'Start' }).tap();
  await expect(ui.dialog.getByRole('alert')).toContainText('Couldn’t start');
  ui.broken.clear();
  await ui.dialog.getByRole('button', { name: 'Start' }).tap();
  await expect(page).toHaveURL(/\/tablet\/workflows\/r9$/);
  expect(ui.sent('POST /workflows')).toMatchObject([{ templateId: 't1' }]);
  await ui.open('/workflows?show=start');
  await ui.button(/Publish a page/).tap();
  await ui.dialog.getByRole('textbox', { name: /page/ }).fill('About us');
  await ui.dialog.getByRole('button', { name: /^(Run|Start)/ }).tap();
  await expect(page).toHaveURL(/\/tablet\/workflows\/r9$/);
  expect(ui.sent('POST /workflows')[1]).toMatchObject({ templateId: 't4', values: [{ name: 'page', value: 'About us' }] });
});

// L2-301 AC6
test('workflows that cannot be read say so', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  ui.broken.add('/workflows').add('/workflows/r2');
  await ui.open('/workflows');
  await expect(page.getByRole('main')).toContainText('Couldn’t load your workflows');
  await ui.open('/workflows/r2');
  await expect(ui.title).toHaveText('Couldn’t load the workflow');
  await ui.open('/workflows/z404');
  await expect(ui.title).toHaveText('Workflow not found');
});

// L2-297 AC6
test('a job toast opens the job in tablet mode', async ({ page }) => {
  const ui = await new TabletPage(page).setup();
  await ui.open();
  await expect(ui.link(/Add pantry list sync/)).toBeVisible();
  ui.jobs[1].status = 'Failed';
  ui.jobs[1].completedAt = new Date().toISOString();
  // A cancel reloads the list, which raises the toast of the other job.
  await ui.link(/Implement CSV/).tap();
  await ui.button('Cancel job').tap();
  await ui.dialog.getByRole('button', { name: 'Cancel job' }).tap();
  await expect(ui.button('View output')).toBeVisible();
  expect(await ui.small()).toEqual([]);
  await ui.button('View output').tap();
  await expect(page).toHaveURL(/\/tablet\/jobs\/j2$/);
});
