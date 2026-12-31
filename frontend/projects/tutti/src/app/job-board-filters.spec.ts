// Acceptance Test
// Traces to: L2-262 (AC1-AC4), L2-264 (AC1-AC4), L2-036, L2-109
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Subject } from 'rxjs';
import { Clock } from './core/clock';
import { JobsStore } from './core/jobs-store';
import { RealtimeEvents } from './core/realtime-events';
import { buttonNamed, renderApp } from './testing/render-app';
import { JOBS, PEER_ID, SELF_ID, at, job, peer } from './testing/fixtures';
import { FakeEventSource } from './testing/fake-event-source';

const THIRD_ID = '33333333-3333-4333-8333-333333333333';
const batch = () => new Promise((r) => setTimeout(r, 60));

describe('Job board Failed tab, Computer filter and Computers panel cleanup (L2-262)', () => {
  afterEach(() => document.body.replaceChildren());

  // L2-262 AC1: Failed tab shows server-backed failed count and filters directly to Failed jobs newest first,
  // even when those failed jobs are older than the newest 50 done jobs.
  it('shows the Failed tab with server-backed failed jobs and Show more paging', async () => {
    const app = await renderApp('/jobs?node=all');
    await app.node();
    await app.peers([peer()]);

    const olderFailed = Array.from({ length: 50 }, (_, i) =>
      job({
        jobId: `fail-${i}`,
        title: `Failed job ${i}`,
        status: 'Failed',
        node: PEER_ID,
        reason: 'exit code 1',
        createdAt: at(10, 0),
        completedAt: at(11, 59 - i),
      }),
    );
    const newerSucceeded = Array.from({ length: 50 }, (_, i) =>
      job({
        jobId: `ok-${i}`,
        title: `Succeeded job ${i}`,
        status: 'Succeeded',
        node: SELF_ID,
        createdAt: at(12, 0),
        completedAt: at(13, 59 - i),
      }),
    );

    for (const r of app.pending('/api/jobs')) {
      const s = r.request.params.get('status');
      if (s === 'active') r.flush({ items: [], total: 0, nextCursor: null });
      else if (s === 'done') r.flush({ items: newerSucceeded, total: 110, nextCursor: 'done-c1' });
      else if (s === 'failed') r.flush({ items: olderFailed, total: 60, nextCursor: 'fail-c1' });
    }
    await app.stable();

    const tabs = [...app.el.querySelectorAll('[role="tab"]')].map((t) => t.getAttribute('aria-label'));
    expect(tabs).toEqual(['All', 'Working 0', 'Done 110', 'Past errors 60']);

    buttonNamed(app.el, 'Past errors 60').click();
    await app.stable();
    expect(app.router.url).toBe('/jobs?node=all&status=failed');
    expect(app.all('.job-list__title').slice(0, 2)).toEqual(['Failed job 0', 'Failed job 1']);
    expect(app.text('.jobs-panel__more-count')).toBe('50 of 60 failed jobs shown');

    buttonNamed(app.el, 'Show more').click();
    const more = app.pending('/api/jobs').find((r) => r.request.params.get('status') === 'failed');
    expect(more).toBeDefined();
    expect(more!.request.params.get('cursor')).toBe('fail-c1');
    more!.flush({
      items: [job({ jobId: 'fail-50', title: 'Failed job 50', status: 'Failed', node: PEER_ID, completedAt: at(9, 0) })],
      total: 60,
      nextCursor: null,
    });
    await app.stable();
    expect(app.el.querySelector('.jobs-panel__more')).toBeNull();
  });

  // L2-262 AC2 & AC3: Computer filter options, URL persistence across job detail, live stability,
  // combined no-results copy and Clear filters.
  it('filters jobs by computer, keeps node in the URL across detail navigation, and clears all filters', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    await app.peers([
      peer(),
      peer({ nodeId: THIRD_ID, name: "Mira's Mac mini", status: 'offline', lastSeen: at(12, 0) }),
    ]);
    await app.jobs(JOBS);

    const select = app.el.querySelector<HTMLSelectElement>('.job-filters__computer select')!;
    expect(select).not.toBeNull();
    expect([...select.options].map((o) => o.textContent?.trim())).toEqual([
      'all computers',
      'this computer',
      'this computer only jobs',
      'external jobs',
      'other computers',
      "Kofi's ThinkPad",
      "Mira's Mac mini",
    ]);

    select.value = PEER_ID;
    select.dispatchEvent(new Event('change'));
    await app.stable();
    expect(app.router.url).toBe(`/jobs?node=${PEER_ID}`);
    expect(app.all('.job-list__title')).toEqual(['Review PR #209: webhook retries']);
    expect(app.text('.job-filters__count')).toBe('1 job');

    // A new job on another computer arriving live must not change the filtered list or count.
    FakeEventSource.last.changed('jobs');
    await batch();
    await app.jobs([
      job({ jobId: 'z9', title: 'Other computer job', status: 'Running', node: SELF_ID, startedAt: at(14, 19) }),
      ...JOBS,
    ]);
    expect(app.all('.job-list__title')).toEqual(['Review PR #209: webhook retries']);
    expect(app.text('.job-filters__count')).toBe('1 job');

    // Selecting Failed + a computer with no failed jobs shows the combined plain-language no-results message.
    buttonNamed(app.el, 'Past errors 1').click();
    await app.stable();
    expect(app.router.parseUrl(app.router.url).queryParams).toEqual({ status: 'failed', node: PEER_ID });
    expect(app.all('.job-list__title')).toEqual(['Review PR #209: webhook retries']);

    select.value = THIRD_ID;
    select.dispatchEvent(new Event('change'));
    await app.stable();
    expect(app.text('.empty__title')).toBe('No jobs match');
    expect(app.text('.empty__text')).toBe("Nothing failed on Mira's Mac mini right now.");

    buttonNamed(app.el, 'Clear filters').click();
    await app.stable();
    expect(app.router.url).toBe('/jobs?node=all');
    expect(select.value).toBe('all');
    expect(app.el.querySelectorAll('.job-list__item').length).toBe(6);
  });

  // L2-262 AC2 & AC3: Server-backed node query when older done/failed pages exist, and malformed node query safety.
  it('loads older server jobs for a selected computer and ignores malformed node IDs on API requests', () => {
    const changes = new Subject<ReadonlySet<string>>();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: RealtimeEvents, useValue: { changes, start: () => undefined } },
      ],
    });
    const http = TestBed.inject(HttpTestingController);
    const store = TestBed.inject(JobsStore);
    store.load();

    http.expectOne((r) => r.url === '/api/jobs' && r.params.get('status') === 'active').flush({ items: [], total: 0, nextCursor: null });
    http.expectOne((r) => r.url === '/api/jobs' && r.params.get('status') === 'done').flush({ items: [], total: 100, nextCursor: 'd1' });
    http.expectOne((r) => r.url === '/api/jobs' && r.params.get('status') === 'failed').flush({ items: [], total: 10, nextCursor: null });

    // Non-GUID node ID must never trigger an invalid GET /api/jobs?node=... call.
    store.selectNode('not-a-guid');
    http.expectNone((r) => r.url === '/api/jobs');

    // Valid GUID with unloaded server pages fetches node-scoped done and failed pages.
    store.selectNode(PEER_ID);
    const nodeDone = http.expectOne((r) => r.url === '/api/jobs' && r.params.get('status') === 'done' && r.params.get('node') === PEER_ID);
    const nodeFailed = http.expectOne((r) => r.url === '/api/jobs' && r.params.get('status') === 'failed' && r.params.get('node') === PEER_ID);
    nodeDone.flush({ items: [job({ jobId: 'nd1', title: 'Old done on peer', status: 'Succeeded', node: PEER_ID })], total: 1, nextCursor: null });
    nodeFailed.flush({ items: [job({ jobId: 'nf1', title: 'Old fail on peer', status: 'Failed', node: PEER_ID })], total: 1, nextCursor: null });

    expect(store.nodeDone()?.map((j) => j.jobId)).toEqual(['nd1']);
    expect(store.nodeFailed()?.map((j) => j.jobId)).toEqual(['nf1']);
    http.verify();
  });

  // L2-262 AC4: Computers panel on /jobs has no Troubleshoot link.
  it('removes the Troubleshoot link from the Computers panel on /jobs', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    await app.jobs(JOBS);
    expect(app.el.querySelector('app-computers-panel a[href="/diagnostics"]')).toBeNull();
    expect(app.el.querySelector('app-computers-panel')?.textContent).not.toContain('Troubleshoot');
  });
});

describe('Past errors within and the computer groups (L2-264)', () => {
  afterEach(() => {
    vi.restoreAllMocks();
    document.body.replaceChildren();
  });

  const minutesAgo = (m: number) => new Date(Date.now() - m * 60_000).toISOString();
  const failed = (jobId: string, minutes: number, over: object = {}) =>
    job({ jobId, title: jobId, status: 'Failed', node: SELF_ID, createdAt: minutesAgo(minutes + 600), completedAt: minutesAgo(minutes), ...over });
  const choose = (select: HTMLSelectElement, value: string) => {
    select.value = value;
    select.dispatchEvent(new Event('change'));
  };
  const windowSelect = (el: HTMLElement) => el.querySelector<HTMLSelectElement>('.job-filters__within select');

  // AC1: only on the Failed tab, optional, in the URL, and jobs age out as time passes.
  it('limits the Failed tab to a recent window and lets jobs age out', async () => {
    const app = await renderApp('/jobs');
    await app.node();
    await app.jobs([failed('ten', 10), failed('twenty', 20), failed('ages', 5000)]);
    expect(windowSelect(app.el)).toBeNull();

    buttonNamed(app.el, 'Past errors 3').click();
    await app.stable();
    const select = windowSelect(app.el)!;
    expect(select.value).toBe('any');
    expect([...select.options].map((o) => o.textContent?.trim())).toEqual([
      'any time', 'last 15 min', 'last 30 min', 'last hour', 'last 6 hours', 'last 24 hours', 'last 7 days',
    ]);
    expect(app.all('.job-list__title')).toEqual(['ten', 'twenty', 'ages']);

    choose(select, '30');
    await app.stable();
    expect(app.router.url).toBe('/jobs?status=failed&within=30');
    expect(app.all('.job-list__title')).toEqual(['ten', 'twenty']);

    TestBed.inject(Clock).now.set(Date.now() + 15 * 60_000);
    await app.stable();
    expect(app.all('.job-list__title')).toEqual(['ten']);

    // Another tab has no window: neither in force nor in the URL.
    buttonNamed(app.el, 'Done 3').click();
    await app.stable();
    expect(windowSelect(app.el)).toBeNull();
    expect(app.router.url).toBe('/jobs?status=done');
    expect(app.el.querySelectorAll('.job-list__item').length).toBe(3);
  });

  it('ignores a window in the URL that is not a choice', async () => {
    const app = await renderApp('/jobs?status=failed&within=7');
    await app.node();
    await app.jobs([failed('ages', 5000)]);
    expect(windowSelect(app.el)!.value).toBe('any');
    expect(app.all('.job-list__title')).toEqual(['ages']);
    expect(app.router.url).toBe('/jobs?status=failed');
  });

  // AC2, AC4
  it('groups jobs by this computer, other computers and This computer only, and names them when nothing matches', async () => {
    const app = await renderApp('/jobs?status=failed');
    await app.node();
    await app.peers([peer()]);
    await app.jobs([
      failed('here', 40),
      failed('there', 50, { node: PEER_ID }),
      failed('private', 60, { localOnly: true }),
      failed('remote', 65, { node: PEER_ID, externalOnly: true }),
      failed('unclaimed', 70, { node: null }),
    ]);
    const computer = app.el.querySelector<HTMLSelectElement>('.job-filters__computer select')!;
    const pick = async (value: string) => {
      choose(computer, value);
      await app.stable();
      return app.all('.job-list__title');
    };
    expect(await pick(SELF_ID)).toEqual(['here', 'private']);
    expect(await pick('local-only')).toEqual(['private']);
    expect(await pick('external-only')).toEqual(['remote']);
    expect(await pick('others')).toEqual(['there', 'remote']);
    expect(app.router.url).toBe('/jobs?status=failed&node=others');

    choose(windowSelect(app.el)!, '15');
    await app.stable();
    expect(app.text('.empty__text')).toBe('Nothing failed on other computers in the last 15 min.');
    await pick('local-only');
    expect(app.text('.empty__text')).toBe('Nothing failed marked This computer only in the last 15 min.');
    await pick('external-only');
    expect(app.text('.empty__text')).toBe('Nothing failed marked Externally in the last 15 min.');

    buttonNamed(app.el, 'Clear filters').click();
    await app.stable();
    expect(app.router.url).toBe('/jobs?node=all');
    expect(computer.value).toBe('all');
    buttonNamed(app.el, 'Past errors 5').click();
    await app.stable();
    expect(windowSelect(app.el)!.value).toBe('any');
  });

  // AC3
  it('asks the server for the window and group when older jobs are not loaded', async () => {
    const app = await renderApp('/jobs?status=failed&within=60&node=all');
    await app.node();
    for (const r of app.pending('/api/jobs')) {
      const s = r.request.params.get('status');
      r.flush({ items: s === 'active' ? [] : [failed('loaded', 5)], total: s === 'active' ? 0 : 90, nextCursor: s === 'failed' ? 'f1' : null });
    }
    await app.stable();
    let [scoped, ...rest] = app.pending('/api/jobs');
    expect(rest).toEqual([]);
    expect(scoped.request.params.get('within')).toBe('60');
    scoped.flush({ items: [failed('loaded', 5)], total: 2, nextCursor: 'w1' });
    await app.stable();
    expect(app.text('.jobs-panel__more-count')).toBe('1 of 2 failed jobs shown');

    buttonNamed(app.el, 'Show more').click();
    [scoped] = app.pending('/api/jobs');
    expect(scoped.request.params.get('cursor')).toBe('w1');
    expect(scoped.request.params.get('within')).toBe('60');
    scoped.flush({ items: [failed('older', 50)], total: 2, nextCursor: null });
    await app.stable();
    expect(app.all('.job-list__title')).toEqual(['loaded', 'older']);

    choose(app.el.querySelector<HTMLSelectElement>('.job-filters__computer select')!, 'others');
    await app.stable();
    const requests = app.pending('/api/jobs').map((r) => r.request.params);
    expect(requests.map((p) => [p.get('status'), p.get('place'), p.get('node'), p.get('within')])).toEqual([
      ['done', 'others', null, null],
      ['failed', 'others', null, '60'],
    ]);
  });
});
