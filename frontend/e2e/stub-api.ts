import type { Page } from '@playwright/test';
import { FACTORY, JOBS, JOIN_CODE, NODE, detail, peer } from '../projects/tutti/src/app/testing/fixtures';

const SETTINGS = {
  name: NODE.name,
  accepting: true,
  slots: 2,
  kinds: ['spec', 'design', 'implement', 'test', 'review'],
  labels: ['gpu'],
  agents: [{ name: 'claude', defaultModel: 'sonnet', timeoutSeconds: 1800 }],
};

const DONE = new Set(['Succeeded', 'Failed', 'Cancelled']);

/** Answers the node's API the way a member of Studio with one peer and five jobs sees it. */
export async function stubApi(page: Page, options: { jobs?: typeof JOBS; factory?: object | null } = {}) {
  const jobs = options.jobs ?? JOBS;
  await page.route('**/api/**', async (route) => {
    const url = new URL(route.request().url());
    const path = url.pathname;
    const json = (body: unknown) => route.fulfill({ json: body });
    const stream = (events = '') =>
      route.fulfill({ status: 200, headers: { 'content-type': 'text/event-stream', 'cache-control': 'no-cache' }, body: `retry: 600000\n\n${events}` });
    if (path === '/api/factory')
      return options.factory === null
        ? route.fulfill({ status: 404, json: { status: 404, title: 'Not in a factory' } })
        : json(options.factory ?? { ...FACTORY, status: 'member' });
    if (path === '/api/node') return json(NODE);
    if (path === '/api/node/settings') return json(SETTINGS);
    if (path === '/api/factory/join-code') return json({ joinCode: JOIN_CODE });
    if (path === '/api/peers') return json([peer()]);
    if (path === '/api/health') return json({ status: 'Healthy', mesh: { status: 'Healthy', mode: 'connected', onlinePeers: 1, group: '239.255.77.77:47700' } });
    if (path === '/api/events') return stream();
    if (path === '/api/jobs') {
      const done = url.searchParams.get('status') === 'done';
      const items = jobs.filter((j) => DONE.has(j.status) === done);
      return json({ items, total: items.length, nextCursor: null });
    }
    const one = /^\/api\/jobs\/([^/]+)(\/events|\/output)?$/.exec(path);
    const summary = one && jobs.find((j) => j.jobId === one[1]);
    if (one && !summary) return route.fulfill({ status: 404, json: { status: 404, title: 'Job not found' } });
    if (summary && !one![2]) {
      const base = detail();
      return json({ ...base, ...summary, draft: { ...base.draft, kind: summary.kind, title: summary.title, priority: summary.priority } });
    }
    if (summary && one![2] === '/events') return json([]);
    if (summary && one![2] === '/output') {
      const lines = ['Cloning harbourlabs/ledger-api', 'Running dotnet test', 'Passed! 128 tests'].map((text) => ({ at: detail().startedAt, text }));
      return stream(`event: snapshot\ndata: ${JSON.stringify({ lines })}\n\n`);
    }
    return route.fulfill({ status: 404, json: { status: 404, title: 'Not found' } });
  });
}
