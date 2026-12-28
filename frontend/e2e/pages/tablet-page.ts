import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { expect, type Locator, type Page } from '@playwright/test';
import { PEER_ID, SELF_ID, job } from '../../projects/tutti/src/app/testing/fixtures';
import { stubApi } from '../stub-api';
import { NOW, RUNS, TEMPLATES } from './workflows-page';

const ago = (minutes: number) => new Date(Date.parse(NOW) - minutes * 60_000).toISOString();
const LEDGER = { url: 'git@github.com:harbourlabs/ledger-api.git', ref: 'main' };
const PANTRY = { url: 'https://github.com/harbourlabs/pantry.git', ref: 'main' };
const SAID = 'The review stopped because two of 128 tests failed. Fix the webhook retries first.';

const card = (id: number, title: string, after: number[], more = {}) => ({
  id, title, after, x: 0, y: 0, kind: 'implement', prompt: 'Do step ' + id, ...more,
});
const definition = (title: string, cards: object[], more = {}) => ({ title, cards, ...more });

/** The routes a paired tablet reaches (L2-304), read from the node's own list. */
const ALLOWED = [...readFileSync(resolve(__dirname, '../../../backend/src/Tutti.Node/Clients/TabletRoutes.cs'), 'utf8').matchAll(/"(GET|POST|PUT) (\/api\/[^"]+)"/g)].map(
  // The jobs and workflows of these tests have ids such as j1. A word such as "email" is a route, not an id.
  ([, method, path]) => new RegExp(`^${method} ${path.replaceAll('{id}', '(?:[a-z]?\\d+|[0-9a-f-]{36})').replaceAll('{card}', '\\d+')}$`),
);

/** Tutti in tablet mode, in a factory with invented jobs and workflows. */
export class TabletPage {
  jobs = [
    job({ jobId: 'j1', title: 'Implement CSV invoice export endpoint', status: 'Running', node: SELF_ID, startedAt: ago(12), createdAt: ago(14), repository: LEDGER }),
    job({ jobId: 'j2', title: 'Add pantry list sync', status: 'Running', node: PEER_ID, startedAt: ago(3), createdAt: ago(5), repository: PANTRY }),
    job({ jobId: 'j3', title: 'Write release notes for 2.4', status: 'Queued', createdAt: ago(2), waiting: { reason: 'all-busy', message: 'Every computer is busy.' } }),
    job({ jobId: 'j4', title: 'Test the export', status: 'Blocked', dependsOn: ['j1'], createdAt: ago(14) }),
    job({ jobId: 'j5', title: 'Review PR #209: webhook retries', status: 'Failed', node: PEER_ID, reason: 'exit code 1', startedAt: ago(100), completedAt: ago(93), createdAt: ago(101) }),
    job({ jobId: 'j6', title: 'Review PR #180', status: 'Failed', node: PEER_ID, reason: 'exit code 1', startedAt: ago(4000), completedAt: ago(3990), createdAt: ago(4001) }),
    job({ jobId: 'j7', title: 'Design CSV invoice export', status: 'Succeeded', node: SELF_ID, startedAt: ago(60), completedAt: ago(40), createdAt: ago(61), repository: LEDGER }),
  ];
  runs: Record<string, unknown>[] = [...RUNS];
  templates: Record<string, unknown>[] = [...TEMPLATES, { id: 't3', title: 'Platform · Deploy watch', count: 1, revision: 1 }, { id: 't4', title: 'Site · Publish a page', count: 1, revision: 1 }];
  readonly broken = new Set<string>();
  /** Every write as "METHOD path", with its body. */
  readonly writes: { what: string; body: Record<string, unknown> | null }[] = [];
  accepting = true;
  /** Settles when the node has opened the terminal. */
  opening: Promise<void> = Promise.resolve();
  /** What the pages of tablet mode called that a paired tablet may not, in this test. */
  static readonly refused = new Set<string>();

  constructor(readonly page: Page) {}

  async setup(): Promise<this> {
    const { page } = this;
    TabletPage.refused.clear();
    page.on('request', (request) => {
      // The owner's own pages, before and after tablet mode, call more.
      if (!new URL(page.url(), 'http://x').pathname.startsWith('/tablet')) return;
      const call = `${request.method()} ${new URL(request.url()).pathname}`;
      // Only the owner on this computer opens a terminal (L2-307). A paired tablet has no button for it.
      if (call === 'POST /api/node/terminal') return;
      if (call.includes(' /api/') && !ALLOWED.some((allowed) => allowed.test(call))) TabletPage.refused.add(call);
    });
    await stubApi(page, { jobs: this.jobs });
    await page.clock.setFixedTime(new Date(NOW));
    await page.route(/\/api\/(jobs|workflows|node)(\/|\?|$)/, (route) => {
      const request = route.request();
      const url = new URL(request.url());
      const path = url.pathname.replace('/api', '');
      const key = path === '/jobs' && request.method() === 'GET' ? '/jobs?' + url.searchParams.get('status') : path;
      if (this.broken.has(path) || this.broken.has(key)) return route.fulfill({ status: 503, json: { title: 'Storage is unavailable' } });
      if (request.method() !== 'GET') {
        const body = request.postDataJSON() as Record<string, unknown> | null;
        this.writes.push({ what: request.method() + ' ' + path, body });
        return this.write(path, body, (json, status = 200) => route.fulfill({ status, json }));
      }
      if (path === '/node/settings') return route.fulfill({ json: { name: 'Ada', accepting: this.accepting, slots: 2, kinds: [], labels: [], agents: [] } });
      if (path === '/node') return route.fulfill({ json: { nodeId: SELF_ID, name: "Ada's MacBook Pro", agents: [], slots: 2, accepting: this.accepting } });
      const found = this.read(path);
      return found === undefined ? route.fallback() : found === null ? route.fulfill({ status: 404 }) : route.fulfill({ json: found });
    });
    return this;
  }

  private read(path: string): unknown {
    if (path === '/workflows') return this.runs;
    if (path === '/workflows/templates') return this.templates;
    if (/^\/workflows\/[^/]+\/notices$/.test(path)) return path.includes('r4') ? [{ kind: 'failed', step: 'Collect references', cause: 'timed-out', attempts: 3 }] : [];
    const template = /^\/workflows\/templates\/(\w+)$/.exec(path)?.[1];
    if (template) return this.template(template);
    const run = /^\/workflows\/(\w+)$/.exec(path)?.[1];
    if (run) return this.run(run);
    const id = /^\/jobs\/(\w+)$/.exec(path)?.[1];
    const found = this.jobs.find((j) => j.jobId === id);
    if (!found) return undefined;
    return {
      ...found, createdBy: SELF_ID,
      draft: { kind: found.kind, title: found.title, prompt: 'Do this: ' + found.title, repository: found.repository, requiredCapabilities: [], priority: 'normal', dependsOn: found.dependsOn, maxAttempts: 3, pushBranch: true },
      ...(found.jobId === 'j5' && { result: { summary: SAID, exitCode: 1 } }),
    };
  }

  private template(id: string): unknown {
    const saved = this.templates.find((t) => t['id'] === id);
    if (!saved) return null;
    const more: Record<string, object> = {
      t3: { cards: [card(1, 'Watch', [], { loop: { interval: 'daily', seconds: 86400, scope: 'workflow' } })] },
      t4: { parameters: [{ name: 'page', defaultValue: '' }], cards: [card(1, 'Publish', [], { prompt: 'Publish {{page}}' })] },
    };
    return { id, revision: 1, definition: definition(String(saved['title']), [card(1, 'Export', []), card(2, 'Check', [1])], more[id]) };
  }

  private run(id: string): unknown {
    const run = this.runs.find((r) => r['id'] === id);
    if (!run) return null;
    const cards = [card(1, 'Build the release', []), card(2, 'Approve the configuration', [1], { kind: 'pause', prompt: 'Check that staging points to the test database.', decision: { approval: true } }), card(3, 'Deploy to staging', [2])];
    const paused = run['status'] === 'Paused';
    return {
      ...run, definition: definition(String(run['title']), cards),
      jobs: [{ cardId: 1, jobId: 'j7', status: 'Succeeded' }, { cardId: 3, jobId: 'j1', status: paused ? 'Blocked' : 'Running' }],
      pauses: id === 'r2' ? [{ cardId: 2, status: paused ? 'Paused' : 'Continued', email: 'Off' }] : [],
    };
  }

  private write(path: string, body: Record<string, unknown> | null, answer: (json: unknown, status?: number) => Promise<void>): Promise<void> {
    if (path === '/node/terminal') return this.opening.then(() => answer(undefined, 204));
    if (path === '/node/settings') {
      this.accepting = body!['accepting'] === true;
      return answer({ accepting: this.accepting });
    }
    if (path === '/jobs') {
      this.jobs.unshift(job({ jobId: 'n1', title: String(body!['title']), status: 'Queued', createdAt: NOW }));
      return answer({ jobId: 'n1', status: 'Queued', deduplicated: false }, 201);
    }
    if (path.endsWith('/retry')) {
      this.jobs.unshift(job({ jobId: 'n2', title: 'Review PR #209: webhook retries', status: 'Queued', createdAt: NOW }));
      return answer({ jobId: 'n2' });
    }
    if (path === '/jobs/j1/cancel') {
      this.jobs = this.jobs.map((j) => (j.jobId === 'j1' ? { ...j, status: 'Cancelled', completedAt: NOW } : j));
      return answer({}, 202);
    }
    if (path === '/workflows') {
      const definition = body!['definition'] as { title: string; cards: object[] };
      this.runs = [{ id: 'r9', title: definition.title, status: 'Running', createdAt: NOW, count: definition.cards.length, hasPendingWork: true, ended: 0 }, ...this.runs];
      return answer({ id: 'r9', definition }, 201);
    }
    const id = path.split('/')[2];
    this.runs = this.runs.map((run) =>
      run['id'] !== id ? run : path.endsWith('/dismiss') ? { ...run, dismissed: true } : { ...run, status: 'Running', hasPauses: false, step: undefined },
    );
    return answer({});
  }

  async open(path = ''): Promise<void> {
    await this.page.goto('/tablet' + path);
    await expect(this.page.getByRole('heading', { level: 1 })).toBeVisible();
  }
  /** Rotates or resizes the screen, and waits until the page has been laid out for it. */
  async resize(width: number, height: number): Promise<void> {
    await this.page.setViewportSize({ width, height });
    await this.page.waitForFunction(
      ([w, h]) => innerWidth === w && innerHeight === h && getComputedStyle(document.documentElement).fontSize === (w < 768 ? '18px' : { larger: '25px', largest: '29px' }[document.documentElement.dataset['textSize']!] ?? '22px'),
      [width, height],
    );
    // Each part of the page follows the new size in its own time. Measure once nothing moves any more.
    let before = '';
    await expect.poll(async () => {
      const now = await this.page.evaluate(() => JSON.stringify([...document.querySelectorAll('button, a, main')].map((el) => el.getBoundingClientRect())));
      const settled = now === before;
      before = now;
      return settled;
    }, { intervals: [150] }).toBe(true);
  }
  place(name: string): Locator {
    return this.page.getByRole('navigation', { name: 'Tablet mode' }).getByRole('link', { name: new RegExp('^' + name) });
  }
  get title(): Locator {
    return this.page.getByRole('heading', { level: 1 });
  }
  link(name: string | RegExp): Locator {
    return this.page.getByRole('main').getByRole('link', { name });
  }
  button(name: string | RegExp): Locator {
    return this.page.getByRole('button', { name });
  }
  option(name: string | RegExp): Locator {
    return this.page.getByRole('radio', { name });
  }
  get dialog(): Locator {
    return this.page.getByRole('dialog');
  }
  get fullScreen(): Locator {
    return this.page.getByRole('button', { name: 'Full screen', exact: true });
  }
  get desktop(): Locator {
    return this.page.getByRole('button', { name: 'Desktop mode', exact: true });
  }
  get terminal(): Locator {
    return this.page.getByRole('button', { name: 'Open terminal', exact: true });
  }
  sent(what: string): Record<string, unknown>[] {
    return this.writes.filter((w) => w.what === what).map((w) => w.body ?? {});
  }

  /** Buttons, links and fields that are smaller than a finger wants, and pairs that overlap (L2-297 AC3). */
  async small(): Promise<string[]> {
    // A heading can appear before the tablet scale and the web font have both taken effect.
    await expect(this.page.locator('html')).toHaveAttribute('data-density', 'tablet');
    return this.page.evaluate(async () => {
      await document.fonts.ready;
      // What still fades in would be left out.
      const ending = document.getAnimations().filter((animation) => animation.effect?.getComputedTiming().iterations !== Infinity);
      await Promise.allSettled(ending.map((animation) => animation.finished));
      const found: string[] = [];
      const boxes: { name: string; box: DOMRect; el: Element }[] = [];
      const open = document.querySelector('[aria-modal=true]') ?? document;
      for (const el of open.querySelectorAll('button, a[href], input, textarea, summary, [role=button]')) {
        // A label around its control is the target.
        const box = (el.closest('label') ?? el).getBoundingClientRect();
        if (!box.width || !(el as HTMLElement).checkVisibility({ opacityProperty: true }) || el.classList.contains('skip-link')) continue;
        const name = (el.getAttribute('aria-label') ?? el.textContent ?? '').trim().slice(0, 40);
        if (box.height < 63.5) found.push(`${name}: ${Math.round(box.height)}px high`);
        for (const other of boxes) {
          const x = Math.min(box.right, other.box.right) - Math.max(box.left, other.box.left);
          const y = Math.min(box.bottom, other.box.bottom) - Math.max(box.top, other.box.top);
          if (x > 1 && y > 1 && !other.el.closest('nav') === !el.closest('nav')) found.push(`${name} overlaps ${other.name}`);
        }
        boxes.push({ name, box, el });
      }
      const walker = document.createTreeWalker(open instanceof Document ? document.body : open, NodeFilter.SHOW_TEXT);
      for (let node = walker.nextNode(); node; node = walker.nextNode()) {
        const parent = node.parentElement!;
        if (!node.textContent!.trim() || !parent.getBoundingClientRect().width || parent.closest('.visually-hidden, script, style, .touch-layout__count, .skip-link')) continue;
        const size = parseFloat(getComputedStyle(parent).fontSize);
        if (size < 20) found.push(`${size}px text: ${node.textContent!.trim().slice(0, 40)}`);
      }
      return found;
    });
  }
  sideways(): Promise<boolean> {
    return this.page.evaluate(() =>
      [document.documentElement, ...document.querySelectorAll('main')].some((el) => el.scrollWidth > el.clientWidth + 1),
    );
  }
}
