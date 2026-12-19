// Traces to: L2-038
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Subject } from 'rxjs';
import { JobDetail } from './job-detail';
import { JobSummary, JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';
import { RealtimeEvents } from '../../core/realtime-events';

const HERE = '11111111-1111-1111-1111-111111111111';
const PEER = '22222222-2222-2222-2222-222222222222';
const ID = 'aaaaaaaa-0000-0000-0000-000000000001';
const DEP = 'bbbbbbbb-0000-0000-0000-000000000002';
const NOW = new Date('2026-12-19T14:20:00Z').getTime();
const at = (minAgo: number) => new Date(NOW - minAgo * 60_000).toISOString();
// Clock times are shown in the reader's own time zone.
const hm = (minAgo: number) => new Date(NOW - minAgo * 60_000).toTimeString().slice(0, 5);

function job(over: Record<string, unknown> = {}) {
  return {
    jobId: ID, status: 'Running', createdBy: HERE, node: PEER, attemptCount: 0, cancelRequested: false,
    createdAt: at(5), startedAt: at(4),
    draft: {
      kind: 'implement', title: 'Implement CSV export', prompt: 'Add GET /api/invoices/export.csv.', priority: 'high',
      repository: { url: 'https://github.com/acme/ledger.git', ref: 'main' }, requiredCapabilities: ['tool:node'],
      dependsOn: [DEP], maxAttempts: 3, pushBranch: true,
    },
    ...over,
  };
}
const events = [
  { type: 'JobCreated', jobId: ID, origin: HERE, sequence: 1, timestamp: 1, at: at(5) },
  { type: 'JobClaimed', jobId: ID, origin: PEER, sequence: 1, timestamp: 2, at: at(4.5), node: PEER },
  { type: 'JobStarted', jobId: ID, origin: PEER, sequence: 2, timestamp: 3, at: at(4), node: PEER },
  { type: 'JobHeartbeat', jobId: ID, origin: PEER, sequence: 3, timestamp: 4, at: at(3), node: PEER },
];

describe('JobDetail', () => {
  let http: HttpTestingController;
  const changes = new Subject<ReadonlySet<string>>();

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(NOW);
    const summaries: Partial<JobSummary>[] = [
      { jobId: DEP, title: 'Design CSV export', status: 'Succeeded', dependsOn: [] },
      { jobId: 'c3', title: 'Review CSV export', status: 'Blocked', dependsOn: [ID] },
    ];
    TestBed.configureTestingModule({
      imports: [JobDetail],
      providers: [
        provideHttpClient(), provideHttpClientTesting(),
        { provide: JobsStore, useValue: { items: signal(summaries) } },
        { provide: NodeInfoStore, useValue: { node: signal({ nodeId: HERE, name: "Ada's MacBook Pro" }) } },
        { provide: RealtimeEvents, useValue: { changes } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => vi.useRealTimers());

  function render(id = ID) {
    const fixture = TestBed.createComponent(JobDetail);
    fixture.componentRef.setInput('jobId', id);
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);
    fixture.autoDetectChanges();
    return { fixture, el: fixture.nativeElement as HTMLElement, closed };
  }
  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const fact = (el: HTMLElement, term: string) => {
    const dt = [...el.querySelectorAll('dt')].find((d) => text(d) === term);
    return dt ? text(dt.nextElementSibling) : null;
  };
  async function load(j = job(), ev = events) {
    const r = render();
    http.expectOne(`/api/jobs/${ID}`).flush(j);
    http.expectOne(`/api/jobs/${ID}/events`).flush(ev);
    await r.fixture.whenStable();
    return r;
  }

  it('shows the status, draft, computer, attempt, dependencies and history', async () => {
    const { el } = await load();
    expect(el.querySelector('[role="dialog"]')?.getAttribute('aria-modal')).toBe('true');
    expect(text(el.querySelector('.drawer__title'))).toBe('Implement CSV export');
    expect(text(el.querySelector('.job-detail__status'))).toBe('Running');
    expect(text(el.querySelector('.kind-tag'))).toBe('implement');
    expect(fact(el, 'Computer')).toBe('computer 22222222');
    expect(fact(el, 'Running for')).toBe(`4:00 · started ${hm(4)}`);
    expect(fact(el, 'Attempt')).toBe('1 of 3');
    expect(fact(el, 'Repository')).toBe('https://github.com/acme/ledger.git @ main');
    expect(fact(el, 'Capabilities')).toBe('tool:node');
    expect(fact(el, 'Queued by')).toBe(`Ada's MacBook Pro at ${hm(5)}`);
    expect(fact(el, 'Runs after')).toBe('Design CSV export · Succeeded');
    expect(fact(el, 'Waiting on it')).toBe('Review CSV export');
    expect(text(el.querySelector('.job-detail__prompt'))).toContain('Add GET /api/invoices/export.csv.');
    expect([...el.querySelectorAll('.history__text')].map(text)).toEqual([
      "Queued on Ada's MacBook Pro", 'Claimed by computer 22222222', 'Started on computer 22222222',
    ]);
  });

  // L2-038 AC3
  it('shows the result of a succeeded job, without Cancel or Retry', async () => {
    const { el } = await load(job({
      status: 'Succeeded', completedAt: at(1), attemptCount: 0,
      result: { summary: 'Export added', exitCode: 0, branch: 'tutti/aaaa-csv', headCommit: 'b81e04d1234' },
    }));
    expect(fact(el, 'Took')).toBe(`3:00 · finished ${hm(1)}`);
    expect(fact(el, 'Result')).toBe('Export added');
    expect(fact(el, 'Exit code')).toBe('0');
    expect(fact(el, 'Branch')).toBe('tutti/aaaa-csv');
    expect(fact(el, 'Head commit')).toBe('b81e04d');
    const buttons = [...el.querySelectorAll('button')].map(text);
    expect(buttons).not.toContain('Cancel job');
    expect(buttons).not.toContain('Retry');
  });

  it('explains a failed job', async () => {
    const { el } = await load(job({ status: 'Failed', completedAt: at(1), attemptCount: 3, result: { exitCode: 1 } }));
    expect(text(el.querySelector('.job-detail__failure'))).toBe('Failed on attempt 3 of 3 · the agent exited with code 1.');
  });

  // L2-038 AC4
  it('shows Job not found with a way back to the jobs', async () => {
    const { el, fixture, closed } = render();
    http.expectOne(`/api/jobs/${ID}`).flush({ title: 'Job not found' }, { status: 404, statusText: 'Not Found' });
    http.match(`/api/jobs/${ID}/events`).filter((r) => !r.cancelled).forEach((r) => r.flush({ title: 'Job not found' }, { status: 404, statusText: 'Not Found' }));
    await fixture.whenStable();
    expect(text(el.querySelector('.drawer__title'))).toBe('Job not found');
    const back = el.querySelector<HTMLAnchorElement>('.empty__actions a')!;
    expect(text(back)).toBe('Back to jobs');
    expect(back.getAttribute('href')).toBe('/');
    back.click();
    expect(closed).toHaveBeenCalled();
  });

  it('shows a load failure with Try again', async () => {
    const { el, fixture } = render();
    http.expectOne(`/api/jobs/${ID}`).flush(null, { status: 503, statusText: 'Unavailable' });
    http.match(`/api/jobs/${ID}/events`).filter((r) => !r.cancelled).forEach((r) => r.flush(null, { status: 503, statusText: 'Unavailable' }));
    await fixture.whenStable();
    expect(text(el.querySelector('[role="alert"] .alert__title'))).toBe("Couldn't load the job");
    el.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    http.expectOne(`/api/jobs/${ID}`);
  });

  it('reloads when this job changes', async () => {
    await load();
    changes.next(new Set(['jobs', 'job:other']));
    http.expectNone(`/api/jobs/${ID}`);
    changes.next(new Set(['jobs', `job:${ID}`]));
    http.expectOne(`/api/jobs/${ID}`).flush(job({ status: 'Succeeded', completedAt: at(0) }));
    http.expectOne(`/api/jobs/${ID}/events`).flush(events);
  });

  it('closes on Escape and the Close button', async () => {
    const { el, closed } = await load();
    el.querySelector('[role="dialog"]')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(closed).toHaveBeenCalledTimes(1);
    el.querySelector<HTMLButtonElement>('.drawer__footer .btn')!.click();
    expect(closed).toHaveBeenCalledTimes(2);
  });
});
