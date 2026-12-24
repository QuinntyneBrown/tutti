// Traces to: L2-069, L2-034
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Subject } from 'rxjs';
import { JobsStore } from './jobs-store';
import { JobDraftStore } from './job-draft-store';
import { NodeInfoStore } from './node-info';
import { RealtimeEvents } from './realtime-events';

describe('Stores', () => {
  let changes: Subject<ReadonlySet<string>>;
  let http: HttpTestingController;

  beforeEach(() => {
    changes = new Subject();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: RealtimeEvents, useValue: { changes, start: () => undefined } }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  const page = (ids: string[], nextCursor: string | null = null, total = ids.length) => ({
    items: ids.map((jobId) => ({ jobId, title: jobId })),
    total,
    nextCursor,
  });
  const active = (r: { url: string; params: { get(k: string): string | null } }) => r.url === '/api/jobs' && r.params.get('status') === 'active';
  const done = (r: { url: string; params: { get(k: string): string | null } }) => r.url === '/api/jobs' && r.params.get('status') === 'done';
  const failed = (r: { url: string; params: { get(k: string): string | null } }) => r.url === '/api/jobs' && r.params.get('status') === 'failed';

  // L2-034; `peers` and `node` too, because a computer coming or going, or this one's owner turning Accept jobs on,
  // changes which queued jobs can run and why (L2-022 AC2, L2-069 AC6).
  it('reloads the jobs list only when the jobs, peers or node scope changes', () => {
    const jobs = TestBed.inject(JobsStore);
    jobs.load();
    http.expectOne(active).flush(page(['a']));
    http.expectOne(done).flush(page([]));
    http.expectOne(failed).flush(page([]));
    expect(jobs.items().map((j) => j.jobId)).toEqual(['a']);

    changes.next(new Set(['factory', 'client-tokens']));
    http.expectNone((r) => r.url === '/api/jobs');

    for (const scope of ['peers', 'node']) {
      changes.next(new Set([scope]));
      http.expectOne(active).flush(page(['a']));
      http.expectOne(done).flush(page([]));
      http.expectOne(failed).flush(page([]));
    }

    changes.next(new Set(['jobs', 'job:b']));
    http.expectOne(active).flush(page(['b', 'a']));
    http.expectOne(done).flush(page([]));
    http.expectOne(failed).flush(page([]));
    expect(jobs.items().map((j) => j.jobId)).toEqual(['b', 'a']);
    http.verify();
  });

  it('follows the cursor until every active job is loaded', () => {
    const jobs = TestBed.inject(JobsStore);
    jobs.load();
    http.expectOne(active).flush(page(['a1', 'a2'], 'next', 3));
    const second = http.expectOne(active);
    expect(second.request.params.get('cursor')).toBe('next');
    second.flush(page(['a3'], null, 3));
    http.expectOne(done).flush(page([]));
    http.expectOne(failed).flush(page([]));
    expect(jobs.items().map((j) => j.jobId)).toEqual(['a1', 'a2', 'a3']);
  });

  // L2-036 AC3: Done shows the 50 newest, and Show more pages with the cursor.
  it('pages the done jobs 50 at a time with the cursor', () => {
    const jobs = TestBed.inject(JobsStore);
    jobs.load();
    http.expectOne(active).flush(page([]));
    const first = http.expectOne(done);
    expect(first.request.params.get('limit')).toBe('50');
    first.flush(page(Array.from({ length: 50 }, (_, i) => `d${i}`), 'c1', 230));
    http.expectOne(failed).flush(page([]));
    expect(jobs.items().length).toBe(50);
    expect(jobs.doneTotal()).toBe(230);
    expect(jobs.hasMoreDone()).toBe(true);

    jobs.loadMoreDone();
    const more = http.expectOne(done);
    expect(more.request.params.get('cursor')).toBe('c1');
    more.flush(page(Array.from({ length: 50 }, (_, i) => `e${i}`), 'c2', 230));
    expect(jobs.items().length).toBe(100);

    // A change reloads the done jobs already shown, not just the first page.
    changes.next(new Set(['jobs']));
    http.expectOne(active).flush(page([]));
    expect(http.expectOne(done).request.params.get('limit')).toBe('100');
    http.expectOne(failed).flush(page([]));
  });

  it('reloads this computer on the node scope', () => {
    TestBed.inject(NodeInfoStore);
    changes.next(new Set(['node']));
    http.expectOne('/api/node').flush({ nodeId: 'n', name: 'Ada' });
    expect(TestBed.inject(NodeInfoStore).node()?.name).toBe('Ada');
  });

  // L2-034 AC3: an unsaved draft keeps its values when jobs change.
  it('never overwrites an unsaved job draft', () => {
    const draft = TestBed.inject(JobDraftStore);
    TestBed.inject(JobsStore);
    draft.update({ title: 'Half-written title', prompt: 'Do the thing' });
    expect(draft.dirty()).toBe(true);

    changes.next(new Set(['jobs']));
    http.match((r) => r.url === '/api/jobs').forEach((r) => r.flush(page([])));
    expect(draft.value().title).toBe('Half-written title');
    expect(draft.value().prompt).toBe('Do the thing');
  });
});
