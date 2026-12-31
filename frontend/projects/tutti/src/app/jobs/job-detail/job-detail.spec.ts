// Traces to: L2-073 AC8 (the Callback section), L2-074 AC6, AC7 (Retrying, Send callback again), L2-038 (the job's own page; AC1 streamed output for jobs on this computer, issue 062; AC5 Cancel job, issue 054; AC3 Retry, issue 055), L2-063 AC2, L2-053, L2-019 AC2, L2-027
import { TestBed } from '@angular/core/testing';
import { clockTimeSeconds } from '../../core/clock';
import { signal, type WritableSignal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { ToastService } from '@tutti/components';
import { JobDetail } from './job-detail';
import { JobSummary, JobsStore } from '../../core/jobs-store';
import { FactoryStore } from '../../core/factory-store';
import { NodeInfoStore } from '../../core/node-info';
import { EVENT_SOURCE, RealtimeEvents } from '../../core/realtime-events';
import { FakeEventSource } from '../../testing/fake-event-source';

const HERE = '11111111-1111-1111-1111-111111111111';
const PEER = '22222222-2222-2222-2222-222222222222';
const ID = 'aaaaaaaa-0000-0000-0000-000000000001';
const DEP = 'bbbbbbbb-0000-0000-0000-000000000002';
const NOW = new Date('2026-12-19T14:20:00Z').getTime();
const at = (minAgo: number) => new Date(NOW - minAgo * 60_000).toISOString();
// Clock times are shown in the reader's own time zone.
const hm = (minAgo: number) => new Date(NOW - minAgo * 60_000).toTimeString().slice(0, 5);
const hms = (minAgo: number) => new Date(NOW - minAgo * 60_000).toTimeString().slice(0, 8);
const OUTPUT_URL = `/api/jobs/${ID}/output`;
const lines = (...texts: string[]) => JSON.stringify({ lines: texts.map((text, i) => ({ at: at(3 - i), text })) });

function job(over: Record<string, unknown> = {}) {
  return {
    jobId: ID, status: 'Running', createdBy: HERE, node: PEER, attemptCount: 0, cancelRequested: false,
    createdAt: at(5), startedAt: at(4),
    draft: {
      title: 'Implement CSV export', prompt: 'Add GET /api/invoices/export.csv.', priority: 'high',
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

describe('JobDetail page', () => {
  let http: HttpTestingController;
  const changes = new Subject<ReadonlySet<string>>();

  beforeEach(() => {
    FakeEventSource.instances = [];
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(NOW);
    const summaries: Partial<JobSummary>[] = [
      { jobId: DEP, title: 'Design CSV export', status: 'Succeeded', dependsOn: [] },
      { jobId: 'c3', title: 'Review CSV export', status: 'Blocked', dependsOn: [ID] },
    ];
    TestBed.configureTestingModule({
      imports: [JobDetail],
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
        { provide: JobsStore, useValue: { items: signal(summaries), state: signal('ready'), load: vi.fn() } },
        { provide: FactoryStore, useValue: { factory: signal({ name: 'Studio' }) } },
        { provide: NodeInfoStore, useValue: { node: signal({ nodeId: HERE, name: "Ada's MacBook Pro" }) } },
        { provide: RealtimeEvents, useValue: { changes } },
        { provide: EVENT_SOURCE, useValue: (u: string) => new FakeEventSource(u) },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => {
    vi.useRealTimers();
    document.body.replaceChildren();
  });

  function render(id = ID) {
    const fixture = TestBed.createComponent(JobDetail);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentRef.setInput('id', id);
    fixture.autoDetectChanges();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }
  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const fact = (el: HTMLElement, term: string) => {
    const dt = [...el.querySelectorAll('dt')].find((d) => text(d) === term);
    return dt ? text(dt.nextElementSibling) : null;
  };
  const button = (el: HTMLElement, name: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => text(b) === name || b.getAttribute('aria-label') === name)!;
  const stream = () => FakeEventSource.instances.filter((s) => s.url === OUTPUT_URL);
  async function answerFiles(files: unknown[] = []) {
    TestBed.tick();
    await Promise.resolve();
    http.expectOne(`/api/jobs/${ID}/artifacts`).flush(files);
  }
  async function load(j = job(), ev = events, output = ['Cloned ledger at main', 'Running tests']) {
    const r = render();
    await r.fixture.whenStable();
    http.expectOne(`/api/jobs/${ID}`).flush(j);
    http.expectOne(`/api/jobs/${ID}/events`).flush(ev);
    if (j.status === 'Succeeded' || j.status === 'Failed') await answerFiles();
    await r.fixture.whenStable();
    stream().at(-1)?.emit('snapshot', lines(...output));
    await r.fixture.whenStable();
    return r;
  }


  // L2-351, L2-038, L2-063 AC7: the job's own page, under the app bar, with its title, status, actions, facts, history and output.
  it('shows the status, evaluation, draft, computer, attempt, dependencies, history and output on its own page', async () => {
    const { el } = await load(job({ lifecycle: 'Working', evaluation: {
      iteration: 3, criteria: ['Totals', 'Archive'],
      tickets: [{ criterion: 0, outcome: 'fix', evidence: 'Reconcile invoices' }],
      findings: [{ criterion: 1, outcome: 'descope', evidence: 'No archive exists' }],
    } }));
    const panel = text(el.querySelector('app-evaluation-progress'));
    expect(panel).toContain('Iteration 3');
    expect(panel).toContain('Ticket 1');
    expect(panel).toContain('Reconcile invoices');
    expect(panel).toContain('Descoped');
    expect(panel).toContain('No archive exists');
    expect(el.querySelector('[role="dialog"]')).toBeNull();
    const page = el.querySelector('tutti-page-layout')!;
    expect(text(page.querySelector('.page-layout__title'))).toBe('Studio');
    expect(text(page.querySelector('main h1'))).toBe('Implement CSV export');
    expect(text(page.querySelector('.job-detail__eyebrow tutti-status-label'))).toBe('Working');
    expect(page.querySelector('.job-detail__eyebrow tutti-priority-tag')?.classList).toContain('priority-tag--high');
    expect(text(page.querySelector('.job-detail__id'))).toBe('job aaaaaaaa');
    expect(page.querySelector('tutti-status-track')?.getAttribute('aria-label')).toBe('Status: Working');
    expect(text(page.querySelector('#job-facts-title'))).toBe('Job');
    expect(fact(el, 'Sent by')).toBe("Tutti app on Ada's MacBook Pro");
    expect(fact(el, 'Computer')).toBe('computer 22222222');
    expect(fact(el, 'Running for')).toBe(`4:00 · started ${hm(4)}`);
    expect(fact(el, 'Attempt')).toBe('3');
    expect(fact(el, 'Repository')).toBe('acme/ledger @ main');
    const repoDd = [...el.querySelectorAll('dt')].find((d) => text(d) === 'Repository')!.nextElementSibling!;
    expect(repoDd.querySelector('[title]')?.getAttribute('title')).toBe('https://github.com/acme/ledger.git');
    expect(fact(el, 'Needs')).toBe('tool:node');
    expect(fact(el, 'Runs after')).toBe('Design CSV export · Done');
    expect(fact(el, 'Waiting on it')).toBe('Review CSV export');
    expect(text(el.querySelector('.job-detail__prompt-text'))).toContain('Add GET /api/invoices/export.csv.');
    expect([...el.querySelectorAll('.job-detail__history-text')].map(text)).toEqual([
      "Queued on Ada's MacBook Pro", 'Claimed by computer 22222222', 'Started on computer 22222222',
    ]);
    const output = el.querySelector('tutti-output-log')!;
    expect(output.querySelector('.output-log')?.classList).toContain('output-log--boxed');
    expect(output.querySelector('h2.output-log__title')?.textContent?.trim()).toBe('Live output');
    expect(text(output.querySelector('.output-log__meta'))).toBe('Streaming from computer 22222222');
    expect([...el.querySelectorAll('.output-log__text')].map(text)).toEqual(['Cloned ledger at main', 'Running tests']);
  });

  // L2-063 AC2: Sent by names the client and whether it is a command line or a web app.
  it('says which client sent the job, and whether it is a command line or a web app', async () => {
    const cli = await load(job({ client: { id: 'c1', name: 'Invoice bot', kind: 'cli' } }));
    expect(fact(cli.el, 'Sent by')).toBe('Invoice bot · command line');
    const sender = [...cli.el.querySelectorAll('dt')].find((d) => text(d) === 'Sent by')!.nextElementSibling!;
    expect(sender.querySelector('.job-detail__sender-icon')?.getAttribute('data-icon')).toBe('terminal');
    expect(text(sender.querySelector('.job-detail__sender-name'))).toBe('Invoice bot');
    cli.fixture.destroy();

    const web = await load(job({ client: { id: 'c2', name: 'Phone app', kind: 'web' } }));
    expect(fact(web.el, 'Sent by')).toBe('Phone app · web app');
    const webSender = [...web.el.querySelectorAll('dt')].find((d) => text(d) === 'Sent by')!.nextElementSibling!;
    expect(webSender.querySelector('.job-detail__sender-icon')?.getAttribute('data-icon')).toBe('app-window');
  });

  // L2-063 AC7: an unknown job reads "Job not found", as before, with the way back.
  it('reads Job not found for an unknown job', async () => {
    const { el, fixture } = render();
    await fixture.whenStable();
    http.expectOne(`/api/jobs/${ID}`).flush({ title: 'Job not found' }, { status: 404, statusText: 'Not Found' });
    http.match(`/api/jobs/${ID}/events`).filter((r) => !r.cancelled).forEach((r) => r.flush(null, { status: 404, statusText: 'Not Found' }));
    await fixture.whenStable();
    const page = el.querySelector('tutti-error-page')!;
    expect(text(page.querySelector('h1, h2'))).toBe('Job not found');
    expect(page.querySelector('a')?.getAttribute('href')).toBe('/jobs');
    expect(text(page.querySelector('a'))).toBe('Back to jobs');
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
    expect(text(el.querySelector('tutti-output-log .output-log__title'))).toBe('Output');
    const buttons = [...el.querySelectorAll('button')].map(text);
    expect(buttons).not.toContain('Cancel job');
    expect(buttons).not.toContain('Retry');
  });

  it('explains a failed job', async () => {
    const { el } = await load(job({ status: 'Failed', completedAt: at(1), attemptCount: 3, result: { exitCode: 1 } }));
    expect(text(el.querySelector('.job-detail__failure'))).toBe('Failed on attempt 3 of 3 · the agent exited with code 1. Retry queues it again from attempt 1.');
  });

  // L2-068 AC7: the Key fact, both arrival times, the note, and the repeat in History.
  it('shows the key, when it arrived, and that the job was kept as one', async () => {
    const bot = { id: 'c1', name: 'Invoice bot', kind: 'cli' };
    const twice = job({ client: bot, idempotencyKey: 'inv-2041', receivedAt: [at(5), at(4.9)] });
    const again = { type: 'JobKeyReceived', jobId: ID, origin: HERE, sequence: 4, timestamp: 5, at: at(4.9), key: 'inv-2041' };
    const { el } = await load(twice, [...events, again]);
    const [first, second] = [at(5), at(4.9)].map((t) => new Date(t).toTimeString().slice(0, 8));
    expect(text(el.querySelector('.job-detail__key'))).toBe('inv-2041');
    expect(text(el.querySelector('.job-detail__key-note'))).toBe(`Received 2× at ${first} and ${second} · one job`);
    expect(text(el.querySelector('.job-detail__sent-again'))).toBe(
      'Sent 2 times, kept as one job. Invoice bot sent it again with the same key, so Tutti answered both requests with this job instead of running it twice.',
    );
    expect([...el.querySelectorAll('.job-detail__history li')].map(text)).toContainEqual(expect.stringContaining('Sent again by Invoice bot with the same key'));
  });

  it('shows the key alone when it arrived once, with no note', async () => {
    const { el } = await load(job({ client: { id: 'c1', name: 'Invoice bot', kind: 'cli' }, idempotencyKey: 'inv-2041', receivedAt: [at(5)] }));
    expect(fact(el, 'Key')).toBe('inv-2041');
    expect(el.querySelector('.job-detail__sent-again')).toBeNull();
  });

  // L2-067: a job its client cancelled says so, and History names the client.
  it('names the client that cancelled the job', async () => {
    const bot = { id: 'c1', name: 'Invoice bot', kind: 'cli' };
    const cancelled = job({ status: 'Cancelled', completedAt: at(1), reason: 'cancelled', client: bot, cancelledBy: bot });
    const asked = { type: 'JobCancelRequested', jobId: ID, origin: HERE, sequence: 4, timestamp: 5, at: at(1.1), client: bot };
    const done = { type: 'JobCancelled', jobId: ID, origin: PEER, sequence: 5, timestamp: 6, at: at(1), reason: 'cancelled' };
    const { el } = await load(cancelled, [...events, asked, done]);
    expect(text(el.querySelector('.job-detail__cancelled'))).toBe('Cancelled by Invoice bot · Retry queues it again from attempt 1.');
    const history = [...el.querySelectorAll('.job-detail__history li')].map(text);
    expect(history).toContainEqual(expect.stringContaining('Cancel requested by Invoice bot'));
    expect(history.at(-1)).toContain('Cancelled by Invoice bot');
  });

  // L2-073 AC8: the Callback section beside the output: the address, the state and each attempt.
  describe('Callback', () => {
    const URL = 'http://invoices.local:8080/tutti/done';
    const bot = { id: 'c1', name: 'Invoice bot', kind: 'cli' };
    const section = (el: HTMLElement) => el.querySelector('.job-detail__side tutti-callback-status')!;

    it('sits between the output and the Output schema', async () => {
      const { el } = await load();
      const side = [...el.querySelector('.job-detail__side')!.children].map((c) => c.tagName.toLowerCase());
      expect(side.indexOf('tutti-callback-status')).toBe(side.indexOf('tutti-schema-check') - 1);
    });

    it("says the Tutti app's own jobs have no callback", async () => {
      const { el } = await load();
      expect(text(section(el).querySelector('h2'))).toBe('Callback');
      expect(text(section(el).querySelector('.callback-status__text'))).toBe('Jobs queued in the Tutti app have no callback.');
    });

    it("names the client that didn't ask for one", async () => {
      const { el } = await load(job({ client: bot }));
      expect(text(section(el).querySelector('.callback-status__text'))).toBe("Invoice bot didn't ask for a callback.");
    });

    it('reads Not sent yet with the address while the job runs', async () => {
      const { el } = await load(job({ client: bot, callback: { url: URL, state: 'waiting', attempts: [], maxAttempts: 1 } }));
      expect(text(section(el).querySelector('.callback-status__state'))).toBe('Not sent yet');
      expect(text(section(el).querySelector('.callback-status__url'))).toBe(`POST ${URL}`);
    });

    it('reads Sent with the time and result of the attempt', async () => {
      const attempt = { at: at(1), result: '200 OK in 184 ms', status: 200, ms: 184, delivered: true, sent: true };
      const done = job({
        client: bot, status: 'Succeeded', completedAt: at(1), result: { summary: 'Done', exitCode: 0 },
        callback: { url: URL, state: 'sent', attempts: [attempt], maxAttempts: 1 },
      });
      const sent = { type: 'CallbackAttempted', jobId: ID, origin: HERE, sequence: 2, timestamp: 6, at: at(1), result: '200 OK in 184 ms', status: 200, delivered: true, sent: true, state: 'sent' };
      const { el } = await load(done, [...events, sent]);
      expect(text(section(el).querySelector('.callback-status__state'))).toBe('Sent');
      const row = section(el).querySelector('.callback-status__attempt')!;
      expect(text(row.querySelector('time'))).toBe(clockTimeSeconds(at(1)));
      expect(row.querySelector('time')!.getAttribute('datetime')).toBe(at(1));
      expect(text(row.querySelector('.callback-status__result'))).toBe('200 OK in 184 ms');
      expect([...el.querySelectorAll('.job-detail__history li')].map(text).at(-1)).toContain('Callback sent · 200 OK in 184 ms');
    });

    it('says the client has not heard when it failed, and the history says why', async () => {
      const attempt = { at: at(1), result: "Not sent: the client's token was revoked", delivered: false, sent: false };
      const done = job({
        client: bot, status: 'Succeeded', completedAt: at(1), result: { summary: 'Done', exitCode: 0 },
        callback: { url: URL, state: 'failed', attempts: [attempt], maxAttempts: 1 },
      });
      const refused = { type: 'CallbackAttempted', jobId: ID, origin: HERE, sequence: 2, timestamp: 6, at: at(1), result: attempt.result, delivered: false, sent: false, state: 'failed' };
      const { el } = await load(done, [...events, refused]);
      expect(text(section(el).querySelector('.callback-status__state'))).toBe('Failed');
      expect(text(section(el).querySelector('tutti-inline-message'))).toBe(
        "Callback failed. Tutti didn't send it, so Invoice bot hasn't heard that this job finished.",
      );
      expect([...el.querySelectorAll('.job-detail__history li')].map(text).at(-1)).toContain("Callback not sent · the client's token was revoked");
    });

    // L2-074 AC6: which attempt comes next, and in how long, by the page's clock.
    it('reads Retrying with the next attempt and when it is due', async () => {
      const tries = [
        { at: at(1), result: '503 Service Unavailable', status: 503, delivered: false, sent: true },
        { at: at(0.5), result: 'No answer after 10 s', delivered: false, sent: true },
      ];
      const nextAt = new Date(NOW + 40_000).toISOString();
      const done = job({
        client: bot, status: 'Succeeded', completedAt: at(1), result: { summary: 'Done', exitCode: 0 },
        callback: { url: URL, state: 'retrying', attempts: tries, maxAttempts: 5, nextAt },
      });
      const { el } = await load(done);
      expect(text(section(el).querySelector('.callback-status__state'))).toBe('Retrying');
      expect(text(section(el).querySelector('.callback-status__text--after'))).toBe("Invoice bot hasn't confirmed yet. Attempt 3 of 5 in 40 s.");
      expect([...section(el).querySelectorAll('.callback-status__count')].map(text)).toEqual(['1 of 5', '2 of 5']);
    });

    const failed = (createdBy = HERE) => job({
      createdBy, client: bot, status: 'Succeeded', completedAt: at(10), result: { summary: 'Done', exitCode: 0 },
      callback: {
        url: URL, state: 'failed', maxAttempts: 5,
        attempts: Array.from({ length: 5 }, (_, i) => ({ at: at(9 - i), result: '502 Bad Gateway', status: 502, delivered: false, sent: true })),
      },
    });

    // L2-074 AC7: only the computer that took the job holds the secret, so only it offers to send again.
    it('offers Send callback again only on the computer that took the job', async () => {
      const here = await load(failed());
      expect(text(section(here.el).querySelector('tutti-inline-message'))).toBe(
        "Callback failed. Tutti tried 5 times and stopped, so Invoice bot hasn't heard that this job finished.",
      );
      expect(button(here.el, 'Send callback again')).toBeTruthy();
    });

    it('does not offer it on another computer', async () => {
      const { el } = await load(failed(PEER));
      expect(section(el).querySelector('.callback-status__action')).toBeNull();
    });

    it('reads Sending… while it sends, then says the client confirmed it and lists the new attempt', async () => {
      const { fixture, el } = await load(failed());
      button(el, 'Send callback again').click();
      await fixture.whenStable();
      const request = http.expectOne(`/api/jobs/${ID}/callback/retry`);
      expect(request.request.method).toBe('POST');
      expect(text(section(el).querySelector('.callback-status__action button'))).toBe('Sending…');
      expect(text(section(el).querySelector('.callback-status__state'))).toBe('Sending…');

      const before = failed();
      const { callback } = before as unknown as { callback: { attempts: object[] } };
      const sent = { at: at(0), result: '200 OK in 211 ms', status: 200, ms: 211, delivered: true, sent: true, manual: true };
      request.flush({ ...before, callback: { ...callback, state: 'sent', attempts: [...callback.attempts, sent] } });
      await fixture.whenStable();

      expect(text(section(el).querySelector('.callback-status__state'))).toBe('Sent');
      expect(text(section(el).querySelector('tutti-inline-message'))).toBe(`Callback sent. Invoice bot confirmed it at ${hms(0)}.`);
      expect(section(el).querySelectorAll('.callback-status__attempt')).toHaveLength(6);
      expect(section(el).querySelector('.callback-status__action')).toBeNull();
    });

    it('offers it again when the send could not be asked for', async () => {
      const { fixture, el } = await load(failed());
      button(el, 'Send callback again').click();
      await fixture.whenStable();
      http.expectOne(`/api/jobs/${ID}/callback/retry`).flush({ title: 'The callback is being sent' }, { status: 409, statusText: 'Conflict' });
      await fixture.whenStable();
      expect(text(section(el).querySelector('.callback-status__action button'))).toBe('Send callback again');
    });
  });

  // L2-066 AC6: the Output schema section beside the output.
  describe('Output schema', () => {
    const schema = { title: 'spec v3', type: 'object', required: ['acceptance_criteria'] };
    const withSchema = (over: Record<string, unknown> = {}) =>
      job({ draft: { ...job().draft, output: { format: 'json', schema } }, ...over });
    const section = (el: HTMLElement) => el.querySelector('.job-detail__side tutti-schema-check')!;

    it("reads No schema for a job that didn't ask for one", async () => {
      const { el } = await load();
      expect(text(section(el).querySelector('h2'))).toBe('Output schema');
      expect(text(section(el).querySelector('.schema-check__text'))).toBe("No schema was asked for, so the output isn't checked.");
      expect(section(el).querySelector('.schema-check__state')).toBeNull();
    });

    it('says the output is checked against the schema, by its title, when the job finishes', async () => {
      const { el } = await load(withSchema());
      expect(text(section(el).querySelector('.schema-check__state'))).toBe('Not checked yet');
      expect(text(section(el).querySelector('.schema-check__name'))).toBe('spec v3');
    });

    it('reads Matched for a succeeded job with a schema', async () => {
      const { el } = await load(withSchema({ status: 'Succeeded', completedAt: at(1), result: { summary: 'Done', exitCode: 0, output: {} } }));
      expect(text(section(el).querySelector('.schema-check__state'))).toBe('Matched');
    });

    it("reads Didn't match with each reason, and the failure says why", async () => {
      const outputErrors = [
        { path: '', message: 'acceptance_criteria is missing; the schema requires it.' },
        { path: '/priority', message: 'priority is "urgent"; the schema allows low, normal or high.' },
      ];
      const failed = withSchema({
        status: 'Failed', completedAt: at(1), attemptCount: 1,
        result: { summary: 'The output does not match the schema', exitCode: 0, output: { priority: 'urgent' }, outputErrors },
      });
      const completed = { type: 'JobCompleted', jobId: ID, origin: PEER, sequence: 4, timestamp: 5, at: at(1), node: PEER, outcome: 'failed', exitCode: 0, outputErrors };
      const { el } = await load(failed, [...events, completed]);
      expect(text(section(el).querySelector('.schema-check__state'))).toBe("Didn't match");
      const reasons = [...section(el).querySelectorAll('ul[aria-label="Why it didn\'t match"] li')].map(text);
      expect(reasons).toEqual(outputErrors.map((e) => e.message));
      expect(text(el.querySelector('.job-detail__failure'))).toBe(
        'Failed on attempt 1 of 3 · the output does not match the schema. Retry queues it again from attempt 1.',
      );
      expect([...el.querySelectorAll('.job-detail__history li')].map(text).at(-1)).toContain('Failed · the output does not match the schema');
    });
  });

  it('shows a load failure with Try again', async () => {
    const { el, fixture } = render();
    await fixture.whenStable();
    http.expectOne(`/api/jobs/${ID}`).flush(null, { status: 503, statusText: 'Unavailable' });
    http.match(`/api/jobs/${ID}/events`).filter((r) => !r.cancelled).forEach((r) => r.flush(null, { status: 503, statusText: 'Unavailable' }));
    await fixture.whenStable();
    const alert = el.querySelector('[role="alert"]')!;
    expect(text(alert.querySelector('.job-detail__message-title'))).toBe("Couldn't load this job");
    expect(text(alert.querySelector('.job-detail__message-text'))).toBe(
      "The Tutti service on this computer isn't answering. It restarts on its own within a few seconds.");
    button(el, 'Try again').click();
    http.expectOne(`/api/jobs/${ID}`);
  });

  // L2-038 AC1 (this computer): the output is streamed; new lines appear as they are written, with their times.
  it('streams output into the panel and stops at the end of the run', async () => {
    const { el, fixture } = await load();
    expect(stream()).toHaveLength(1);
    expect([...el.querySelectorAll('.output-log__time')].map(text)).toEqual([hms(3), hms(2)]);
    stream()[0].emit('output', lines('Wrote src/export.ts'));
    await fixture.whenStable();
    expect([...el.querySelectorAll('.output-log__text')].map(text)).toEqual([
      'Cloned ledger at main', 'Running tests', 'Wrote src/export.ts',
    ]);
    stream()[0].emit('end');
    expect(stream()[0].closed).toBe(true);
    http.expectNone(OUTPUT_URL);
  });

  // A reconnect sends the snapshot again: it replaces the lines instead of repeating them.
  it('replaces the lines with each snapshot', async () => {
    const { el, fixture } = await load();
    stream()[0].emit('snapshot', lines('Cloned ledger at main', 'Running tests', 'Wrote src/export.ts'));
    await fixture.whenStable();
    expect(el.querySelectorAll('.output-log__line')).toHaveLength(3);
  });

  // The stream ends when no run is active here; when the job starts running again, it is opened again.
  it('opens the stream again when an ended job is running again', async () => {
    const { fixture } = await load(job({ status: 'Queued', node: null, startedAt: null }), events, []);
    stream()[0].emit('end');
    changes.next(new Set([`job:${ID}`]));
    http.expectOne(`/api/jobs/${ID}`).flush(job());
    http.expectOne(`/api/jobs/${ID}/events`).flush(events);
    await fixture.whenStable();
    expect(stream()).toHaveLength(2);
    expect(stream()[1].closed).toBe(false);
  });

  // L2-019 AC2, L2-038 AC7: output lines are tinted by content (strong, ok, failed, default).
  it('tints output lines by content (strong, ok, failed, default)', async () => {
    const { el } = await load(job(), events, [
      'Output truncated',
      'Created src/Export.cs',
      'Passed!  - Failed: 0, Passed: 37',
      'Failed ExportTests.WritesCsv [4 s]',
      'Running dotnet test',
    ]);
    const texts = [...el.querySelectorAll('.output-log__text')];
    expect(texts[0].classList).toContain('output-log__text--strong');
    expect(texts[1].classList).toContain('output-log__text--strong');
    expect(texts[2].classList).toContain('output-log__text--ok');
    expect(texts[3].classList).toContain('output-log__text--failed');
    expect(texts[4].className.trim()).toBe('output-log__text');
  });

  it('closes the stream when the page closes', async () => {
    const { fixture } = await load();
    fixture.destroy();
    expect(stream()[0].closed).toBe(true);
  });

  // L2-069 AC7 (L2-022 AC2): a job no computer can take says why, its first sentence in bold and each capability in mono,
  // and its Computer fact reads "None can take it". The node decides, so it shows at once.
  const queued = (waiting: unknown) => job({ status: 'Queued', node: null, startedAt: null, createdAt: at(0.01), waiting });
  const XCODE = {
    reason: 'missing-capabilities', capabilities: ['tool:xcode'],
    message: 'No computer can take this job. None has tool:xcode. It stays queued until a computer with tool:xcode joins Studio, or you cancel it.',
  };

  it('says why no computer can take a queued job', async () => {
    const { el } = await load(queued(XCODE), events, []);
    const message = el.querySelector('.job-detail__waiting')!;
    expect(text(message)).toBe(XCODE.message);
    expect(text(message.querySelector('.inline-message__lead'))).toBe('No computer can take this job.');
    expect([...message.querySelectorAll('.job-detail__mono')].map(text)).toEqual(['tool:xcode', 'tool:xcode']);
    expect(fact(el, 'Computer')).toBe('None can take it');
    expect(text(el.querySelector('.job-detail__none'))).toBe('None can take it');
  });

  it('gives each reason in its own words', async () => {
    const message = 'No computer can take this job. None is accepting jobs. It stays queued until an owner turns on Accept jobs, or you cancel it.';
    const { el } = await load(queued({ reason: 'no-computer-accepting', message }), events, []);
    expect(text(el.querySelector('.job-detail__waiting'))).toBe(message);
    expect(el.querySelector('.job-detail__waiting .job-detail__mono')).toBeNull();
  });

  it('shows no warning while every computer that can run it is busy', async () => {
    const { el } = await load(queued({ reason: 'all-busy', message: 'Every computer that can run this job is busy. It starts when one is free.' }), events, []);
    expect(el.querySelector('.job-detail__waiting')).toBeNull();
    expect(fact(el, 'Computer')).toBe('Not claimed yet');
  });

  // L2-069 AC6: a queued job is read again when the computers change, so its reason follows them.
  it('reloads a queued job when the computers or this computer\'s settings change', async () => {
    await load(queued(XCODE), events, []);
    for (const scope of ['peers', 'node']) {
      changes.next(new Set([scope]));
      http.expectOne(`/api/jobs/${ID}`).flush(queued(null));
      http.expectOne(`/api/jobs/${ID}/events`).flush(events);
    }
  });

  // L2-034: only this job's scope reloads it.
  // L2-038 AC5, L2-027: Cancel job asks first, sends the cancel, and the page shows the new status without a reload.
  describe('Cancel job', () => {
    const dialog = () => document.querySelector<HTMLElement>('.dialog__panel[role="dialog"]');
    async function openCancel(j = job()) {
      const r = await load(j);
      button(r.el, 'Cancel job').click();
      await r.fixture.whenStable();
      return r;
    }

    it('asks before cancelling a running job and names the computer that stops', async () => {
      const r = await openCancel();
      expect(text(dialog()!.querySelector('.dialog__title'))).toBe('Cancel “Implement CSV export”?');
      expect(text(dialog()!.querySelector('.dialog__text p'))).toBe(
        'The agent on computer 22222222 stops within a few seconds and its unpushed work is discarded.');
      expect(document.activeElement).toBe(button(dialog()!, 'Keep running'));
      http.expectNone(`/api/jobs/${ID}/cancel`);

      button(dialog()!, 'Keep running').click();
      await r.fixture.whenStable();
      expect(dialog()).toBeNull();
      http.expectNone(`/api/jobs/${ID}/cancel`);
    });

    // L2-032: the jobs that wait on this one are cancelled with it, and the dialog names them.
    it('names the jobs that wait on it and will be cancelled too', async () => {
      await openCancel();
      expect([...dialog()!.querySelectorAll('.dialog__text p')].map(text)).toEqual([
        'The agent on computer 22222222 stops within a few seconds and its unpushed work is discarded.',
        '1 job waits on this one and will be cancelled too: Review CSV export.',
      ]);
      expect(text(dialog()!.querySelector('.cancel-job__job'))).toBe('Review CSV export');
    });

    it('says a queued job leaves the queue', async () => {
      await openCancel(job({ status: 'Queued', node: null, startedAt: null }));
      expect(text(dialog()!.querySelector('.dialog__text p'))).toBe('The job leaves the queue and no computer will run it.');
    });

    it('sends the cancel, shows Cancelling…, then the new status without a reload', async () => {
      const r = await openCancel();
      button(dialog()!, 'Cancel job').click();
      await r.fixture.whenStable();
      const req = http.expectOne({ url: `/api/jobs/${ID}/cancel`, method: 'POST' });
      expect(text(dialog()!.querySelector('.dialog__footer .button--danger'))).toBe('Cancelling…');
      expect(button(dialog()!, 'Keep running').hasAttribute('disabled')).toBe(true);

      req.flush({ jobId: ID, status: 'Running', cancelRequested: true }, { status: 202, statusText: 'Accepted' });
      await r.fixture.whenStable();
      expect(dialog()).toBeNull();
      http.expectOne(`/api/jobs/${ID}`).flush(job({ cancelRequested: true, cancelRequestedAt: at(2), lastHeartbeatAt: at(3) }));
      http.expectOne(`/api/jobs/${ID}/events`).flush(events);
      await r.fixture.whenStable();
      expect(text(r.el.querySelector('.job-detail__eyebrow tutti-status-label'))).toBe('Working');
      expect(text(r.el.querySelector('.job-detail__pending'))).toContain('Last runner update');
      const busy = r.el.querySelector<HTMLButtonElement>('.job-detail__actions .button--secondary')!;
      expect(text(busy)).toBe('Cancelling…');
      expect(busy.getAttribute('aria-busy')).toBe('true');

      changes.next(new Set([`job:${ID}`]));
      http.expectOne(`/api/jobs/${ID}`).flush(job({ status: 'Cancelled', cancelRequested: true, completedAt: at(0), reason: 'cancelled' }));
      http.expectOne(`/api/jobs/${ID}/events`).flush(events);
      await r.fixture.whenStable();
      expect(text(r.el.querySelector('.job-detail__eyebrow tutti-status-label'))).toBe('Done');
      expect([...r.el.querySelectorAll('.job-detail__actions button')].map(text)).not.toContain('Cancel job');
    });

    it('keeps the dialog open and says so when the cancel fails', async () => {
      const r = await openCancel();
      button(dialog()!, 'Cancel job').click();
      await r.fixture.whenStable();
      http.expectOne(`/api/jobs/${ID}/cancel`).flush(null, { status: 503, statusText: 'Unavailable' });
      await r.fixture.whenStable();
      expect(text(dialog()!.querySelector('[role="alert"]'))).toBe(
        "The job wasn't cancelled. Tutti on this computer didn't answer. Try again.");
      expect(text(dialog()!.querySelector('.dialog__footer .button--danger'))).toBe('Cancel job');
    });

    it('closes and shows the finished job when it finished first (409)', async () => {
      const r = await openCancel();
      button(dialog()!, 'Cancel job').click();
      await r.fixture.whenStable();
      http.expectOne(`/api/jobs/${ID}/cancel`).flush({ title: 'The job has already finished' }, { status: 409, statusText: 'Conflict' });
      await r.fixture.whenStable();
      expect(dialog()).toBeNull();
      http.expectOne(`/api/jobs/${ID}`).flush(job({ status: 'Succeeded', completedAt: at(0) }));
      http.expectOne(`/api/jobs/${ID}/events`).flush(events);
    });
  });

  // L2-038 AC3, L2-027 AC3: Retry shows only for Failed and Cancelled jobs and queues a new job linked to this one.
  describe('Retry', () => {
    const actions = (el: HTMLElement) => [...el.querySelectorAll('.job-detail__actions button')].map(text);

    it('shows Retry for a failed job, without Cancel job', async () => {
      const { el } = await load(job({ status: 'Failed', completedAt: at(1), attemptCount: 3, result: { exitCode: 1 } }));
      expect(actions(el)).toEqual(['Create follow-up', 'Retry']);
    });

    it('shows Cancel job, not Retry, for a running job', async () => {
      const { el } = await load();
      expect(actions(el)).toEqual(['Create follow-up', 'Cancel job']);
    });

    it('queues the retry and offers to open the new job', async () => {
      const { el, fixture } = await load(job({ status: 'Cancelled', completedAt: at(1), cancelRequested: true, reason: 'cancelled' }));
      const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      button(el, 'Retry').click();
      await fixture.whenStable();
      const req = http.expectOne({ url: `/api/jobs/${ID}/retry`, method: 'POST' });
      expect(text(el.querySelector('.job-detail__actions .button--secondary'))).toBe('Retrying…');

      req.flush({ jobId: 'new-job', status: 'Queued', deduplicated: false, retryOf: ID }, { status: 202, statusText: 'Accepted' });
      await fixture.whenStable();
      const toast = TestBed.inject(ToastService).toasts().at(-1)!;
      expect(toast).toMatchObject({ tone: 'success', title: 'Retry queued', text: '“Implement CSV export”', action: 'View job' });
      TestBed.inject(ToastService).act(toast.id);
      expect(navigate).toHaveBeenCalledWith(['/jobs', 'new-job'], { queryParamsHandling: 'preserve' });
      expect(text(el.querySelector('.job-detail__actions .button--secondary'))).toBe('Retry');
    });

    it('says so when the retry fails', async () => {
      const { el, fixture } = await load(job({ status: 'Failed', completedAt: at(1), attemptCount: 3, result: { exitCode: 1 } }));
      button(el, 'Retry').click();
      await fixture.whenStable();
      http.expectOne(`/api/jobs/${ID}/retry`).flush(null, { status: 503, statusText: 'Unavailable' });
      await fixture.whenStable();
      expect(TestBed.inject(ToastService).toasts().at(-1)).toMatchObject({
        tone: 'danger', title: "The job wasn't retried", text: "Tutti on this computer didn't answer. Try again.",
      });
    });
  });

  // L2-097. A live update makes files available on the same page.
  it('reloads when this job changes and shows its files on completion', async () => {
    const { el, fixture } = await load();
    http.expectNone(`/api/jobs/${ID}/artifacts`);
    changes.next(new Set(['jobs', 'job:other', 'peers', 'node']));
    http.expectNone(`/api/jobs/${ID}`);
    changes.next(new Set(['jobs', `job:${ID}`]));
    http.expectOne(`/api/jobs/${ID}`).flush(job({ status: 'Succeeded', completedAt: at(0) }));
    http.expectOne(`/api/jobs/${ID}/events`).flush(events);
    await answerFiles([{ jobId: ID, title: 'Implement CSV export', files: [{ id: 'file', name: 'data.csv', size: 2048 }] }]);
    await fixture.whenStable();
    expect(text(el.querySelector('.artifacts__size'))).toBe('2 KB');
    expect(button(el, 'Download data.csv')).toBeTruthy();
  });

  // L2-038, L2-063 AC7: the Jobs link returns to the list and keeps its filters.
  it('links back to Jobs, keeping the list\'s filters', async () => {
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/?status=runningtest');
    const { el } = await load();
    const back = el.querySelector<HTMLAnchorElement>('a.page-layout__back')!;
    expect(text(back)).toBe('Jobs');
    expect(back.getAttribute('href')).toBe('/jobs?status=runningtest');
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    back.click();
    expect(navigate).toHaveBeenCalledWith('/jobs?status=runningtest');
  });

  it('has no Close button: it is a page, not a drawer', async () => {
    const { el } = await load();
    expect([...el.querySelectorAll('button')].map(text)).not.toContain('Close');
  });
});
