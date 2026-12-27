// Traces to: L2-288 AC1–2, AC4, AC7; L2-289 AC1–2, AC5; L2-290 AC1–2, AC5–6, AC8. The real pages with isolated owner responses.
import AxeBuilder from '@axe-core/playwright';
import { expect, test, type Page } from '@playwright/test';
import { stubApi } from './stub-api';

async function checkLayout(page: Page) {
  for (const width of [320, 768, 1280]) {
    await page.setViewportSize({ width, height: 800 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(width);
  }
  const axe = await new AxeBuilder({ page }).analyze();
  expect(axe.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious')).toEqual([]);
}

test('adds, changes and removes a folder', async ({ page }) => {
  await stubApi(page);
  let folders: { name: string; path: string; access: string }[] = [];
  let failing = true;
  let refuse = true;
  await page.route('**/api/node/access**', async (route) => {
    const request = route.request();
    if (request.method() === 'GET') return route.fulfill(failing ? { status: 503, json: {} } : { json: { folders, signIns: [], toolServers: [], toolAgents: [], workflows: [] } });
    if (request.method() === 'DELETE') {
      folders = [];
      return route.fulfill({ status: 204 });
    }
    if (refuse) {
      refuse = false;
      return route.fulfill({ status: 400, json: { errors: { path: ['There is no such folder on this computer.'] } } });
    }
    const body = request.postDataJSON();
    const name = decodeURIComponent(new URL(request.url()).pathname.split('/').pop()!);
    folders = [{ name: body.name ?? name, path: body.path, access: body.access }];
    return route.fulfill({ json: folders[0] });
  });
  await page.goto('/settings/job-access');
  await expect(page.getByText('Couldn’t load job access.')).toBeVisible();
  failing = false;
  await page.getByRole('button', { name: 'Try again' }).click();
  const panel = page.getByRole('region', { name: 'Local folders' });
  await expect(panel.getByText('No folders. Jobs see only their own.')).toBeVisible();

  await panel.getByRole('button', { name: 'Add folder' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Add folder' }).click();
  await expect(dialog.getByText('Give the folder a name.')).toBeVisible();
  await dialog.getByRole('textbox', { name: 'Name' }).fill('Photo library');
  await dialog.getByRole('textbox', { name: 'Folder on this computer' }).fill('D:\\Photos\\Library');
  await dialog.getByRole('button', { name: 'Add folder' }).click();
  await expect(dialog.getByText('There is no such folder on this computer.')).toBeVisible();
  await dialog.getByRole('combobox', { name: 'Access' }).selectOption('read');
  await expect(dialog.getByText('this prevents mistakes, not misuse')).toBeVisible();
  await checkLayout(page);
  await dialog.getByRole('button', { name: 'Add folder' }).click();
  await expect(panel.getByText('D:\\Photos\\Library · Read only: jobs get a copy')).toBeVisible();
  await checkLayout(page);

  await panel.getByRole('button', { name: 'Edit Photo library' }).click();
  await dialog.getByRole('textbox', { name: 'Name' }).fill('Library');
  await dialog.getByRole('combobox', { name: 'Access' }).selectOption('write');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(panel.getByText('D:\\Photos\\Library · Read and write')).toBeVisible();
  await panel.getByRole('button', { name: 'Edit Library' }).click();
  await dialog.getByRole('button', { name: 'Remove' }).click();
  await expect(panel.getByText('No folders. Jobs see only their own.')).toBeVisible();
});

test('a step asks for a folder by name, and says when nobody has it', async ({ page }) => {
  await stubApi(page);
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  const definition = {
    title: 'Upload photos',
    cards: [{ id: 1, kind: 'custom', title: 'Upload', prompt: 'Upload the photos', after: [], x: 40, y: 60, access: { folders: ['Contracts'] } }],
  };
  const sent: (typeof definition)[] = [];
  await page.route('**/api/workflows**', (route) => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/templates/saved')) return route.fulfill({ json: { id: 'saved', definition, revision: 1 } });
    if (path.endsWith('/access')) return route.fulfill({ json: { folders: [{ name: 'photo-library', computers: ['Studio Mac'] }], signIns: [{ name: 'studio', computers: ['Studio Mac'] }, { name: 'Print lab', computers: ['Studio Mac'] }], toolServers: [{ name: 'studio-tools', computers: ['Studio Mac'] }], allowed: ['studio'] } });
    if (route.request().method() === 'POST') {
      sent.push(route.request().postDataJSON().definition);
      return route.fulfill({ status: 503, json: { title: 'Try again shortly.' } });
    }
    return route.fulfill({ json: [] });
  });
  await page.goto('/workflows/new?template=saved');
  const access = page.getByRole('group', { name: 'Access' });
  await expect(access.getByText('On Studio Mac')).toHaveCount(3);
  await expect(access.getByText('No computer online offers it.')).toBeVisible();
  await access.getByRole('checkbox', { name: 'Folder: photo-library' }).check();
  await access.getByRole('checkbox', { name: 'Folder: Contracts' }).click();
  await expect(access.getByRole('checkbox', { name: 'Folder: Contracts' })).toHaveCount(0);
  await expect(access.getByText('Not allowed for this workflow. Change it in Settings, under Job access.')).toHaveCount(1);
  await access.getByRole('checkbox', { name: 'Sign-in: studio' }).check();
  await access.getByRole('checkbox', { name: 'Tool server: studio-tools' }).check();
  await checkLayout(page);
  await page.getByRole('button', { name: /^Run/ }).first().click();
  await expect.poll(() => sent.length).toBe(1);
  expect(sent[0].cards[0].access).toEqual({ folders: ['photo-library'], signIns: ['studio'], toolServers: ['studio-tools'] });
});

test('saves a sign-in without showing its values again, and shows what used it', async ({ page }) => {
  await stubApi(page);
  const workflows = [
    { key: '1a2b3c4d', title: 'Publish a client gallery' },
    { key: '5e6f7a8b', title: 'Suggest titles and tags' },
  ];
  const run = '22222222-0000-4000-8000-000000000001';
  let signIns: object[] = [];
  let refuse = true;
  const sent: { values: Record<string, string | null>; workflows: string[]; name?: string }[] = [];
  await page.route('**/api/node/access**', async (route) => {
    const request = route.request();
    if (request.method() === 'GET') return route.fulfill({ json: { folders: [], signIns, toolServers: [], toolAgents: [], workflows } });
    if (request.method() === 'DELETE') {
      signIns = [];
      return route.fulfill({ status: 204 });
    }
    if (refuse) {
      refuse = false;
      return route.fulfill({ status: 400, json: { errors: { values: ['The value of STUDIO_PASSWORD needs at least 6 characters on one line.'] } } });
    }
    const body = request.postDataJSON();
    sent.push(body);
    signIns = [
      {
        name: body.name ?? 'Studio',
        variables: Object.keys(body.values),
        workflows: workflows.filter((w) => body.workflows.includes(w.key)),
        uses: [{ jobId: '33333333-0000-4000-8000-000000000001', runId: run, workflow: workflows[0].title, title: 'Upload the edited photos', at: '2025-04-19T18:42:00Z' }],
      },
    ];
    return route.fulfill({ json: signIns[0] });
  });
  await page.goto('/settings/job-access');
  const panel = page.getByRole('region', { name: 'Sign-ins' });
  await expect(panel.getByText('No sign-ins.')).toBeVisible();
  await panel.getByRole('button', { name: 'Add sign-in' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('textbox', { name: 'Name' }).fill('Studio');
  await dialog.getByRole('textbox', { name: 'Variable' }).fill('studio_password');
  await dialog.getByLabel('Value', { exact: true }).fill('abc');
  await dialog.getByRole('checkbox', { name: workflows[0].title }).check();
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog.getByText('needs at least 6 characters')).toBeVisible();
  await dialog.getByLabel('Value', { exact: true }).fill('correct horse');
  await checkLayout(page);
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(panel.getByText(/^STUDIO_PASSWORD · Publish a client gallery · Last used/)).toBeVisible();
  expect(sent[0]).toEqual({ values: { STUDIO_PASSWORD: 'correct horse' }, workflows: ['1a2b3c4d'] });

  await panel.getByRole('button', { name: 'Edit Studio' }).click();
  await expect(dialog.getByLabel('Value', { exact: true })).toHaveValue('');
  await expect(dialog.getByRole('link', { name: /Upload the edited photos/ })).toHaveAttribute('href', `/workflows/${run}`);
  await dialog.getByRole('button', { name: 'Add value' }).click();
  await dialog.getByRole('textbox', { name: 'Variable' }).nth(1).fill('STUDIO_USER');
  await dialog.getByLabel('Value', { exact: true }).nth(1).fill('owner@studio');
  await checkLayout(page);
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect.poll(() => sent.length).toBe(2);
  expect(sent[1]).toEqual({ name: 'Studio', values: { STUDIO_PASSWORD: null, STUDIO_USER: 'owner@studio' }, workflows: ['1a2b3c4d'] });
  await panel.getByRole('button', { name: 'Edit Studio' }).click();
  await dialog.getByRole('button', { name: 'Delete' }).click();
  await expect(panel.getByText('No sign-ins.')).toBeVisible();
});

// The node lets a run use a sign-in only if its steps are exactly the saved ones (L2-289 AC3).
test('running a saved workflow sends exactly the steps that were saved', async ({ page }) => {
  await stubApi(page);
  await page.addInitScript(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
  });
  type Definition = { cards: { x: number; y: number }[] };
  let definition: Definition = {
    title: 'Upload photos',
    parameters: [{ name: 'album', defaultValue: 'Harbour' }],
    cards: [
      { id: 1, kind: 'custom', title: 'Upload', prompt: 'Upload {{album}}', after: [], x: 40, y: 60, access: { signIns: ['studio'] } },
      { id: 2, kind: 'pause', title: 'Check', prompt: 'Look at it', after: [1], x: 40, y: 200, decision: { kind: 'approve' } },
      { id: 3, kind: 'implement', title: 'Publish', prompt: 'Publish it', after: [2], x: 40, y: 340, repository: { url: 'git@github.com:studio/site.git', ref: 'main' }, onFailure: 'repair' },
    ],
  } as unknown as Definition;
  let ran: Definition | undefined;
  await page.route('**/api/workflows**', (route) => {
    const path = new URL(route.request().url()).pathname;
    const body = route.request().method() === 'POST' ? route.request().postDataJSON() : null;
    if (path.endsWith('/templates') && body) {
      definition = body.definition;
      return route.fulfill({ json: { id: 'saved', definition, revision: 2 } });
    }
    if (path.endsWith('/templates/saved')) return route.fulfill({ json: { id: 'saved', definition, revision: 1 } });
    if (path.endsWith('/access')) return route.fulfill({ json: { folders: [], signIns: [], toolServers: [], allowed: [] } });
    if (body) {
      ran = body.definition;
      return route.fulfill({ status: 503, json: { title: 'Try again shortly.' } });
    }
    return route.fulfill({ json: [] });
  });
  await page.goto('/workflows/new?template=saved');
  await page.getByRole('button', { name: /^(Update|Save changes)/ }).first().click();
  await expect(page).toHaveURL(/\/workflows\?tab=templates$/);
  await page.goto('/workflows/new?template=saved');
  await page.getByRole('button', { name: /^Run/ }).first().click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Start run' }).click();
  await expect.poll(() => ran).toBeTruthy();
  expect(ran).toEqual(definition);
});

test('adds a tool server after testing it, and says which agent can’t use it', async ({ page }) => {
  await stubApi(page);
  let toolServers: object[] = [];
  const sent: object[] = [];
  const answers: object[] = [
    { ok: false, error: 'It refused the sign-in (401).' },
    { ok: true, tools: ['list_sessions', 'upload_photo', 'create_gallery', 'publish'] },
  ];
  await page.route('**/api/node/access**', async (route) => {
    const request = route.request();
    if (request.method() === 'GET')
      return route.fulfill({
        json: { folders: [], signIns: [{ name: 'Studio', variables: ['STUDIO_TOKEN'], workflows: [], uses: [] }], toolServers, toolAgents: [{ name: 'claude', supported: true }, { name: 'codex', supported: false }], workflows: [] },
      });
    if (request.method() === 'DELETE') {
      toolServers = [];
      return route.fulfill({ status: 204 });
    }
    const body = request.postDataJSON();
    sent.push(body);
    if (request.method() === 'POST') return route.fulfill({ json: answers.shift() });
    if (body.target.startsWith('http:')) return route.fulfill({ status: 400, json: { errors: { target: ['Use an https address without a user name.'] } } });
    toolServers = [{ name: body.name ?? 'studio-tools', target: body.target, signIn: body.signIn, tools: 4 }];
    return route.fulfill({ json: toolServers[0] });
  });
  await page.goto('/settings/job-access');
  const panel = page.getByRole('region', { name: 'Tool servers' });
  await expect(panel.getByText('No tool servers.')).toBeVisible();
  await panel.getByRole('button', { name: 'Add tool server' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog.getByText('Give the tool server a name.')).toBeVisible();
  await expect(dialog.getByText('Enter a command or an address.')).toBeVisible();
  await dialog.getByRole('textbox', { name: 'Name' }).fill('studio-tools');
  await dialog.getByRole('textbox', { name: 'Command or address' }).fill('http://studio.local/mcp');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog.getByText('Use an https address without a user name.')).toBeVisible();
  await dialog.getByRole('textbox', { name: 'Command or address' }).fill('https://studio.local/mcp');
  await dialog.getByRole('button', { name: 'Test connection' }).click();
  await expect(dialog.getByText('Couldn’t connect. It refused the sign-in (401).')).toBeVisible();
  await checkLayout(page);
  await dialog.getByRole('combobox', { name: 'Sign-in' }).selectOption('Studio');
  await expect(dialog.getByText('Couldn’t connect.')).toHaveCount(0);
  await expect(dialog.getByText('acts with this account')).toBeVisible();
  await dialog.getByRole('button', { name: 'Test connection' }).click();
  await expect(dialog.getByText('Connected. 4 tools: list_sessions, upload_photo, create_gallery and 1 more.')).toBeVisible();
  await checkLayout(page);
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(panel.getByText('https://studio.local/mcp · Signs in with Studio · 4 tools')).toBeVisible();
  expect(sent.at(-1)).toEqual({ target: 'https://studio.local/mcp', signIn: 'Studio' });
  await expect(page.getByText('because it runs with your own arguments: Codex')).toBeVisible();
  await checkLayout(page);
  await panel.getByRole('button', { name: 'Edit studio-tools' }).click();
  await expect(dialog.getByRole('combobox', { name: 'Sign-in' })).toHaveValue('Studio');
  await dialog.getByRole('button', { name: 'Remove' }).click();
  await expect(panel.getByText('No tool servers.')).toBeVisible();
});

test('a job’s page lists the tools that its agent called', async ({ page }) => {
  const at = (s: number) => new Date(Date.UTC(2025, 3, 19, 14, 30, s)).toISOString();
  await stubApi(page, {
    jobs: [
      {
        jobId: 't1', kind: 'custom', title: 'Upload the edited photos', status: 'Succeeded', node: null, startedAt: at(0), completedAt: at(50),
        run: {
          agent: 'claude',
          tools: [
            { server: 'studio-tools', tool: 'upload_photo', at: at(41) },
            { server: 'studio-tools', tool: 'create_gallery', at: at(44), failed: true },
          ],
          toolCalls: 23,
        },
      } as never,
    ],
  });
  await page.goto('/jobs/t1');
  const tools = page.getByRole('region', { name: 'Tools used' });
  await expect(tools.getByText('The last 2 of 23 calls.')).toBeVisible();
  await expect(tools.getByRole('listitem')).toHaveCount(2);
  await expect(tools.getByRole('listitem').first()).toContainText(/upload_photo\s*studio-tools · \d+:30:41/);
  await expect(tools.getByRole('listitem').nth(1)).toContainText('Failed');
  await checkLayout(page);
});
