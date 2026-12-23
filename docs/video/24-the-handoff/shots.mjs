// Photograph the production Angular UI offline. Every request terminates in this process.
// Takes three trusted, unmodified template exports. See README for the filenames.
import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve, sep } from 'node:path';
import { chromium } from 'playwright';

const here = import.meta.dirname;
const www = resolve(here, '../../../backend/src/Tutti.Node/wwwroot');
const outputs = join(here, 'shots');
const inputs = JSON.parse(readFileSync(join(here, 'inputs.json')));
const keys = ['read', 'hill', 'test'];
const origin = 'http://localhost:7791';
const viewport = { width: 1440, height: 960 };
const paths = {};
const [source, mode] = process.argv.slice(2);
if (!source) throw Error('Pass the directory with the three private workflow exports.');
const templates = Object.entries(inputs).map(([title, questions], i) => {
  const file = JSON.parse(readFileSync(join(source, title + '.workflow.json')));
  const { definition } = file;
  assert.equal(file.format, 'tutti.workflow');
  assert.equal(definition.title, title);
  assert.equal(definition.cards.length, [5, 11, 4][i]);
  assert.deepEqual(
    definition.parameters.map((p) => p.name),
    Object.keys(questions),
  );
  for (const [j, p] of definition.parameters.entries()) {
    const { answer, ...guide } = questions[p.name];
    p.wizard = { order: j + 1, ...guide };
    p.defaultValue = answer;
  }
  if (mode === '--prepare') {
    const out = resolve(here, '../.cache/24-the-handoff/rehearsal');
    mkdirSync(out, { recursive: true });
    writeFileSync(join(out, title + '.workflow.json'), JSON.stringify(file, null, 2));
  }
  for (const p of definition.parameters) {
    if (['Audience', 'Goal'].includes(p.name)) p.defaultValue = '';
  }
  return { id: keys[i], revision: 1, definition };
});
if (mode === '--prepare') process.exit(0);
assert.ok(existsSync(join(www, 'index.html')), 'Build the frontend first');
mkdirSync(outputs, { recursive: true });
const browser = await chromium.launch();
try {
  const page = await browser.newPage({
    viewport,
    deviceScaleFactor: 3,
    colorScheme: 'dark',
    reducedMotion: 'reduce',
    serviceWorkers: 'block',
  });
  page.setDefaultTimeout(9000);
  const errors = [];
  page.on('pageerror', (e) => errors.push(e.message));
  const launches = [];
  const node = {
    nodeId: '11111111-1111-4111-8111-111111111111',
    name: 'Studio',
    agents: [{ name: 'codex', installed: true }],
    slots: 2,
    accepting: true,
  };
  await page.route('**/*', async (route) => {
    const req = route.request();
    const url = new URL(req.url());
    const path = url.pathname;
    if (url.origin !== origin) return route.abort();
    const json = (body) => route.fulfill({ json: body });
    if (req.method() === 'POST' && path === '/api/workflows') {
      const body = req.postDataJSON();
      launches.push(body);
      return json(body);
    }
    if (req.method() !== 'GET') return route.abort();
    if (path.startsWith('/api/')) {
      switch (path) {
        case '/api/factory':
          return json({ factoryId: '00000000000000000000000000000001', name: 'Home lab', status: 'member' });
        case '/api/node':
          return json(node);
        case '/api/node/settings':
          return json({ ...node, kinds: ['review', 'test', 'spec', 'design', 'implement'], labels: [] });
        case '/api/health':
          return json({ status: 'Healthy', mesh: { status: 'Healthy', mode: 'connected' } });
        case '/api/events':
          return route.fulfill({ contentType: 'text/event-stream', body: 'retry: 600000\n\n' });
        case '/api/workflows/templates':
          return json(
            templates.map(({ id, revision, definition: d }) => ({
              id,
              revision,
              title: d.title,
              count: d.cards.length,
            })),
          );
      }
      const template = templates.find((t) => path === '/api/workflows/templates/' + t.id);
      if (template) return json(template);
      const run = launches.find((r) => path === '/api/workflows/' + r.id);
      if (run)
        return json({
          ...run,
          source: run.definition,
          createdAt: '2026-12-23T10:15:00Z',
          status: 'Queued',
          jobs: [],
        });
      return json([]);
    }
    const resource = resolve(www, '.' + (req.resourceType() === 'document' ? '/index.html' : path));
    if (!resource.startsWith(www + sep) || !existsSync(resource)) return route.abort();
    return route.fulfill({ path: resource });
  });
  await page.addInitScript((suggestion) => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    localStorage.setItem('tutti.manualJobKind', 'true');
    // A fixed demonstration response keeps this shoot repeatable without a model download.
    Object.defineProperty(window, 'LanguageModel', {
      value: {
        availability: async () => 'available',
        create: async () => ({
          prompt: async (text) => {
            if (!text.includes('"parameter":"Goal"')) throw Error('Wrong question');
            return suggestion;
          },
          destroy() {},
        }),
      },
    });
  }, inputs['Principal Engineer'].Goal.answer);

  const button = (name) => page.getByRole('button', { name, exact: true });
  const link = (name) => page.getByRole('link', { name });
  const answer = page.getByRole('textbox', { name: 'Your answer', exact: true });
  const dialog = page.getByRole('dialog');
  const nextFrame = () =>
    page.evaluate(() => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(() => r()))));
  async function capture(name, controls = {}, panel = true) {
    await page.mouse.move(1, 1);
    if (controls.answer) await controls.answer.evaluate((el) => (el.scrollTop = 0));
    await page.evaluate(() => document.fonts.ready);
    await nextFrame();
    const rect = panel ? await dialog.boundingBox() : { x: 0, y: 0, ...viewport };
    const marks = {};
    for (const [key, loc] of Object.entries(controls)) {
      const box = await loc.boundingBox();
      assert.ok(box, name + ' missing ' + key);
      marks[key] = [box.x - rect.x, box.y - rect.y, box.width, box.height].map(
        (n) => Math.round(10 * n) / 10,
      );
    }
    paths[name] = { w: rect.width, h: rect.height, marks };
    if (name === 'read-Audience') {
      paths[name].typing = await answer.evaluate((el) => {
        const styles = getComputedStyle(el);
        const ctx = document.createElement('canvas').getContext('2d');
        ctx.font = styles.fontWeight + ' ' + styles.fontSize + ' ' + styles.fontFamily;
        return {
          paper: styles.backgroundColor,
          inset: parseFloat(styles.paddingLeft) + parseFloat(styles.borderLeftWidth),
          widths: Array.from(el.value, (_, i) => Math.ceil(ctx.measureText(el.value.slice(0, i + 1)).width)),
        };
      });
    }
    await (panel ? dialog : page).screenshot({
      path: join(outputs, name + '.png'),
      animations: 'disabled',
      caret: 'hide',
    });
    console.log(name, rect.width, rect.height);
  }
  for (const t of templates) {
    const { id, definition } = t;
    const questions = inputs[definition.title];
    await page.goto(origin + '/workflows');
    await link(definition.title).waitFor();
    if (id === 'read')
      await capture(
        'templates',
        Object.fromEntries(templates.map((t) => [t.id, link(t.definition.title)])),
        false,
      );
    await link(definition.title).click();
    const launch = button('Run workflow with wizard');
    await launch.waitFor();
    await capture(
      id + '-editor',
      { run: button('Run workflow'), wizard: launch, config: button('Configure wizard') },
      false,
    );
    await launch.click();
    for (const [index, [key, field]] of Object.entries(questions).entries()) {
      const last = index === definition.parameters.length - 1;
      const name = id + '-' + key;
      const go = button(last ? 'Review' : 'Next');
      await page.getByRole('heading', { name: field.question, exact: true }).waitFor();
      await button('Suggest answer').waitFor();
      const focus = { answer, go, ask: button('Suggest answer'), all: button('All questions') };
      if (field.tooltip) focus.tip = button('More information');
      if (key === 'Audience') {
        await capture('read-empty', focus);
        await answer.fill(field.answer);
      }
      if (key === 'Goal') {
        await capture('test-empty', focus);
        await button('Suggest answer').click();
        await button('Use suggestion').waitFor();
        await capture('test-response', { ...focus, use: button('Use suggestion') });
        await button('Use suggestion').click();
        await nextFrame();
      }
      assert.equal(await answer.inputValue(), field.answer);
      await capture(name, focus);
      if (key === 'ErrorCosts') {
        await button('More information').click();
        await page.getByRole('tooltip').waitFor();
        await capture('hill-cost-tip', focus);
        await page.keyboard.press('Escape');
      }
      await go.click();
    }
    const confirm = button('Start run');
    await confirm.waitFor();
    assert.ok(await confirm.isEnabled());
    const preview = dialog.getByText('Preview prompts', { exact: true });
    await capture(id + '-review', { go: confirm, preview });
    if (id === 'test') {
      await preview.click();
      await page.locator('.wizard__context').first().waitFor();
      await preview.evaluate((el) => el.scrollIntoView({ block: 'start' }));
      // Scroll to the substituted example in each job. Keep the reviewer’s role visible.
      const lines = [questions.Workload.answer, questions.Goal.answer, questions.QualityBar.answer, null];
      await dialog.locator('.wizard__context .wizard__answer').evaluateAll((prompts, lines) => {
        if (prompts.length !== lines.length) throw Error('Prompt count changed');
        prompts.forEach((el, i) => {
          if (!lines[i]) return;
          const s = el.firstChild;
          const start = s.textContent.indexOf(lines[i]);
          if (start < 0) throw Error('Missing example in job ' + (i + 1));
          const block = document.createRange();
          block.setStart(s, start);
          block.setEnd(s, start + lines[i].length);
          const heading = i ? parseFloat(getComputedStyle(el).lineHeight) : 0;
          el.scrollTop = block.getBoundingClientRect().top - el.getBoundingClientRect().top - 4 - heading;
        });
      }, lines);
      await capture('test-preview', { go: confirm, preview });
    }
    await confirm.click();
    await page.waitForURL((url) => url.pathname.startsWith('/workflows/') && !url.pathname.endsWith('new'));
    const post = launches.at(-1);
    assert.deepEqual(
      post.values.map((p) => p.value),
      Object.values(questions).map((q) => q.answer),
    );
    assert.equal(post.definition.cards.length, definition.cards.length);
  }
  assert.equal(launches.length, 3);
  assert.deepEqual(errors, []);
  writeFileSync(join(outputs, 'paths.json'), JSON.stringify(paths, null, 1) + '\n');
} finally {
  await browser.close();
}
