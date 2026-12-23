// Replay the filmed interactions against the offline design study. No Tutti API is involved.
import assert from 'node:assert/strict';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { chromium, firefox, webkit } from 'playwright';
import { actions, practice } from './edit.js';
import { readFileSync } from 'node:fs';

const data = JSON.parse(readFileSync(join(import.meta.dirname, 'inputs.json')));
assert.deepEqual(
  practice(data).map((r) => r.cost),
  [12, 1, 5],
);
for (const engine of [chromium, firefox, webkit]) {
  const browser = await engine.launch({
    executablePath: engine === firefox ? process.env.PLAYWRIGHT_FIREFOX_EXECUTABLE_PATH : undefined,
  });
  try {
    const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, reducedMotion: 'reduce' });
    const problems = [];
    page.setDefaultTimeout(5000);
    page.on('pageerror', (e) => problems.push(e.message));
    page.on('request', (r) => {
      if (!r.url().startsWith('file:')) problems.push(r.url());
    });
    await page.goto(pathToFileURL(join(import.meta.dirname, 'study.html')).href);
    const act = (id) => page.locator('[data-action="' + id + '"]');
    const visible = (el) =>
      el.evaluate((node) => {
        const r = node.getBoundingClientRect();
        return (
          r.left >= 0 &&
          r.top >= 0 &&
          r.bottom <= innerHeight &&
          r.right <= innerWidth &&
          node.contains(document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2))
        );
      });
    const state = () => page.evaluate(() => window.studyState());
    assert.equal(await visible(act('job')), false);
    await page.mouse.move(441, 466);
    await page.mouse.wheel(0, 250);
    await page.waitForFunction(() => window.scrollY > 0);
    await act('job').click();
    assert.match(await page.getByRole('dialog').innerText(), /Job #31/);
    await page.keyboard.press('Escape');
    await page.evaluate(() => scrollTo(0, 0));
    assert.equal((await state()).views.length, 1);
    for (const [time, x, y, action] of actions) {
      if (action === 'menu' && time > 159 && time < 161) {
        await page.keyboard.press('j');
        assert.equal((await state()).started, true);
      }
      const id = await page.evaluate(
        ([x, y]) => document.elementFromPoint(x, y)?.closest('[data-action]')?.dataset.action,
        [x, y],
      );
      assert.equal(
        id,
        action === 'drop' ? 'counts' : action,
        'At ' + time + 's expected ' + action + ' but found ' + id,
      );
      if (action === 'lift') {
        await page.mouse.move(x, y);
        await page.mouse.down();
      } else if (action === 'drop') {
        await page.mouse.move(x, y, { steps: 16 });
        await page.mouse.up();
      } else {
        await page.mouse.click(x, y);
        if (action === 'name') await act('name').fill('Release Watch');
        if (action === 'title') await act('title').fill('Release alerts');
      }
      if (action === 'save' || action === 'release') {
        const s = await state();
        assert.equal(s.active, 1);
        assert.equal(s.views[0].name, 'Overview');
        assert.deepEqual(
          s.views[0].tiles.map((t) => t.title),
          ['Job counts', 'Machines', 'Runs', 'Events'],
        );
        assert.equal(s.views[0].tiles[3].faults, false);
        const v = s.views[1];
        assert.equal(v.name, 'Release Watch');
        assert.deepEqual(
          v.tiles.map((t) => t.title),
          ['Release alerts', 'Job counts', 'Machines', 'Runs'],
        );
        assert.equal(v.tiles[0].wide, true);
        assert.equal(v.tiles[0].faults, true);
        assert.ok(await visible(act('job')));
        assert.ok(await visible(page.locator('[data-queue]')));
      }
      if (action === 'overview') {
        assert.equal((await state()).active, 0);
        assert.equal(await visible(act('job')), false);
      }
    }
    assert.equal(await page.evaluate(() => scrollY), 0);
    assert.match(await page.getByRole('dialog').innerText(), /Job #31/);
    await page.keyboard.press('Escape');
    await act('edit').click();
    await act('events').click();
    const customTitle = 'Release "alerts" <on call>';
    await act('title').fill(customTitle);
    assert.equal(await act('events').getAttribute('aria-label'), customTitle);
    await act('down').click();
    assert.equal((await state()).draft.tiles[1].title, customTitle);
    await act('up').click();
    assert.equal((await state()).draft.tiles[0].title, customTitle);
    await act('title').fill('  ');
    assert.equal(await act('save').isDisabled(), true);
    await page.getByRole('button', { name: 'Cancel', exact: true }).click();
    assert.equal((await state()).views[1].tiles[0].title, 'Release alerts');
    assert.equal((await state()).started, true);
    await act('menu').click();
    await act('duplicate').click();
    await act('name').pressSequentially('  overview ');
    assert.ok(
      await act('create').isDisabled(),
      'Duplicate names are ambiguous after trimming and case folding',
    );
    await page.keyboard.press('Escape');
    await page.setViewportSize({ width: 375, height: 812 });
    await page.goto('about:blank');
    await page.goto(pathToFileURL(join(import.meta.dirname, 'study.html')).href + '#release-watch');
    assert.equal((await state()).views[1].tiles[0].title, 'Release alerts');
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1));
    assert.ok(await visible(act('job')));
    await act('job').click();
    assert.match(await page.getByRole('dialog').innerText(), /Job #31/);
    await page.keyboard.press('Escape');
    await page.locator('#fit').click();
    assert.equal(await page.locator('#study').evaluate((el) => el.getBoundingClientRect().width), 1280);
    await page.locator('#fit').click();
    assert.ok(
      await page.locator('#study').evaluate((el) => el.getBoundingClientRect().width <= innerWidth + 1),
    );
    assert.deepEqual(problems, []);
    console.log(
      engine.name(),
      'All ' +
        actions.length +
        ' gestures match the film. Overview scrolls. Release Watch opens #31 in one click with the queue visible.',
    );
  } finally {
    await browser.close();
  }
}
