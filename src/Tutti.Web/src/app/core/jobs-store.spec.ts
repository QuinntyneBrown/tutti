// Traces to: L2-034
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

  it('reloads the jobs list only when the jobs scope changes', () => {
    const jobs = TestBed.inject(JobsStore);
    jobs.load();
    http.expectOne((r) => r.url === '/api/jobs').flush({ items: [{ jobId: 'a', title: 'One' }], total: 1, nextCursor: null });
    expect(jobs.items().map((j) => j.jobId)).toEqual(['a']);

    changes.next(new Set(['peers']));
    http.expectNone((r) => r.url === '/api/jobs');

    changes.next(new Set(['jobs', 'job:b']));
    http.expectOne((r) => r.url === '/api/jobs').flush({ items: [{ jobId: 'b', title: 'Two' }, { jobId: 'a', title: 'One' }], total: 2, nextCursor: null });
    expect(jobs.items().map((j) => j.jobId)).toEqual(['b', 'a']);
    http.verify();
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
    http.match((r) => r.url === '/api/jobs').forEach((r) => r.flush({ items: [], total: 0, nextCursor: null }));
    expect(draft.value().title).toBe('Half-written title');
    expect(draft.value().prompt).toBe('Do the thing');
  });
});
