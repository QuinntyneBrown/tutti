import { expect, type Locator, type Page } from '@playwright/test';
import { stubApi } from '../stub-api';

/** 09:30 on a Sunday. All names are invented. */
export const NOW = '2026-12-27T14:30:00Z';

const run = (id: string, title: string, status: string, createdAt: string, count: number, more = {}) => ({
  id, title, status, createdAt, count, ...more,
});
export const RUNS = [
  run('r1', 'Research · Weekly price refresh', 'Running', '2026-12-27T14:06:00Z', 3, { hasPendingWork: true, ended: 1, templateId: 't0' }),
  run('r2', 'Invoice Studio · Staging release', 'Paused', '2026-12-27T12:10:00Z', 8, { hasPauses: true, hasPendingWork: true, ended: 5, step: 'Approve the configuration' }),
  run('r3', 'Invoice Studio · Invoice export', 'Succeeded', '2026-12-27T11:00:00Z', 3, { ended: 3, endedAt: '2026-12-27T11:22:40Z', templateId: 't1' }),
  run('r4', 'Harbour · Visual research', 'Failed', '2026-12-27T02:40:00Z', 32, { ended: 32, endedAt: '2026-12-27T05:52:00Z', step: 'Collect references', cause: 'timed-out', templateId: 't2' }),
  run('r5', 'Harbour · Gallery', 'Succeeded', '2026-12-24T14:00:00Z', 16, { ended: 16, endedAt: '2026-12-24T14:00:42Z' }),
  run('r6', 'Harbour · Gallery', 'Failed', '2026-12-24T11:00:00Z', 16, { ended: 16, endedAt: '2026-12-24T12:05:00Z', step: 'Sort the pictures', cause: 'unknown' }),
  run('r7', '# Goal\nKeep the docs true', 'Completed with gaps', '2026-12-23T15:00:00Z', 1, { ended: 1, endedAt: '2026-12-26T19:10:00Z' }),
  run('r8', 'Coverage review', 'Cancelled', '2026-12-22T16:00:00Z', 1, { ended: 0 }),
];
export const TEMPLATES = [
  { id: 't1', title: 'Invoice Studio · Invoice export', count: 3, revision: 4, lastRun: { id: 'r3', createdAt: '2026-12-27T11:00:00Z', status: 'Succeeded' } },
  { id: 't2', title: 'Harbour · Visual research', count: 32, revision: 1, lastRun: { id: 'r4', createdAt: '2026-12-27T02:40:00Z', status: 'Failed' } },
];

/** The Workflows page and a node that answers with invented workflows. */
export class WorkflowsPage {
  runs: Record<string, unknown>[] = [...RUNS];
  templates: Record<string, unknown>[] = [...TEMPLATES];
  loops: Record<string, unknown>[] = [
    { id: 'l1', title: 'Platform · Network check', lastRunId: 'r3', seconds: 86400, nextAt: '2026-12-28T06:00:00Z', stopped: false },
  ];
  schedules: Record<string, unknown>[] = [
    { id: 's1', kind: 'workflow', title: 'Research · Weekly price refresh', nextAt: '2026-12-27T23:00:00Z', everySeconds: 3600, lastId: 'r1' },
    { id: 's2', kind: 'job', title: 'Clean the build folder', nextAt: '2026-12-27T20:00:00Z' },
  ];
  /** Paths that answer 503. */
  readonly broken = new Set<string>();
  readonly writes: string[] = [];

  constructor(readonly page: Page) {}

  async setup(): Promise<this> {
    await stubApi(this.page);
    await this.page.clock.setFixedTime(new Date(NOW));
    await this.page.route(/\/api\/(workflows|schedules)(\/|\?|$)/, (route) => {
      const request = route.request();
      const path = new URL(request.url()).pathname.replace('/api', '');
      if (this.broken.has(path)) return route.fulfill({ status: 503, json: { title: 'Storage is unavailable' } });
      if (request.method() !== 'GET') {
        this.writes.push(request.method() + ' ' + path);
        if (path.endsWith('/dismiss')) this.runs = this.runs.map((run) => (path.includes('/' + run['id'] + '/') ? { ...run, dismissed: true } : run));
        if (path.endsWith('/dismiss')) return route.fulfill({ status: 204 });
        const id = path.split('/').find((part) => /^[tsl]\d$/.test(part));
        this.templates = this.templates.filter((x) => x['id'] !== id);
        this.loops = this.loops.filter((x) => x['id'] !== id);
        this.schedules = this.schedules.filter((x) => x['id'] !== id);
        return route.fulfill({ status: 204 });
      }
      const lists: Record<string, unknown> = {
        '/workflows': this.runs, '/workflows/templates': this.templates, '/workflows/loops': this.loops, '/schedules': this.schedules,
        '/workflows/score': { jobsCompleted: 0, runs: [], causes: {} },
      };
      return path in lists ? route.fulfill({ json: lists[path] }) : route.fulfill({ status: 404 });
    });
    return this;
  }

  open(query = ''): Promise<unknown> {
    return this.page.goto('/workflows' + query);
  }

  tab(name: string): Locator {
    return this.page.getByRole('tab', { name: new RegExp('^' + name) });
  }
  filter(name: string): Locator {
    return this.page.getByRole('tablist', { name: 'Status' }).getByRole('tab', { name: new RegExp('^' + name) });
  }
  /** A section of the overview. */
  section(name: string): Locator {
    return this.page.getByRole('region', { name: new RegExp('^' + name) });
  }
  get search(): Locator {
    return this.page.getByRole('searchbox', { name: 'Search by name or project' });
  }
  get rows(): Locator {
    return this.page.locator('tbody tr');
  }
  row(name: string): Locator {
    return this.rows.filter({ hasText: name });
  }
  async names(): Promise<string[]> {
    return this.rows.getByRole('link').evaluateAll((links) => links.map((a) => a.textContent!.trim()));
  }
  async expectNames(names: string[]): Promise<void> {
    await expect.poll(() => this.names()).toEqual(names);
  }
  async menu(row: string, action: string): Promise<void> {
    await this.page.getByRole('button', { name: 'More actions for ' + row, exact: true }).click();
    await this.page.getByRole('menuitem', { name: action }).click();
  }
}
