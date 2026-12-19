// Traces to: L2-036, L2-052
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router, provideRouter } from '@angular/router';
import { JobsPanel } from './jobs-panel';
import { JobSummary, JobsStore } from '../../core/jobs-store';
import { NewJobDialogState } from '../../core/new-job-dialog-state';
import { NodeInfoStore } from '../../core/node-info';

const HERE = '11111111-1111-1111-1111-111111111111';
const NOW = new Date('2026-12-19T14:20:00Z').getTime();

function job(over: Partial<JobSummary>): JobSummary {
  return {
    jobId: crypto.randomUUID(), kind: 'implement', title: 'A job', priority: 'normal', status: 'Queued', node: null,
    attemptCount: 0, maxAttempts: 3, cancelRequested: false, reason: null, createdAt: new Date(NOW - 60_000).toISOString(),
    startedAt: null, completedAt: null, dependsOn: [], ...over,
  };
}

describe('JobsPanel', () => {
  const items = signal<JobSummary[]>([]);
  const state = signal<'idle' | 'loading' | 'ready' | 'error'>('ready');
  const load = vi.fn();
  const doneTotal = signal(0);
  const hasMoreDone = signal(false);
  const loadMoreDone = vi.fn();

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
    vi.setSystemTime(NOW);
    items.set([]);
    state.set('ready');
    load.mockReset();
    doneTotal.set(0);
    hasMoreDone.set(false);
    loadMoreDone.mockReset();
    TestBed.configureTestingModule({
      imports: [JobsPanel],
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        { provide: JobsStore, useValue: { items, state, total: signal(0), load, doneTotal, hasMoreDone, loadMoreDone } },
        { provide: NodeInfoStore, useValue: { node: signal({ nodeId: HERE, name: "Ada's MacBook Pro" }), state: signal('ready') } },
      ],
    });
  });

  afterEach(() => {
    vi.useRealTimers();
    document.body.replaceChildren();
  });

  async function render(url = '/jobs') {
    await TestBed.inject(Router).navigateByUrl(url);
    const fixture = TestBed.createComponent(JobsPanel);
    document.body.appendChild(fixture.nativeElement);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }
  const rows = (el: HTMLElement) => [...el.querySelectorAll<HTMLElement>('.job-list__item')];
  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const titles = (el: HTMLElement) => rows(el).map((r) => text(r.querySelector('.job-list__title')));
  const tab = (el: HTMLElement, label: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('[role="tab"]')].find((t) => text(t).startsWith(label))!;
  const button = (el: HTMLElement, name: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => text(b) === name)!;

  // L2-036 AC1: running rows show their computer and a timer that ticks every second.
  it('shows the computer and a running timer for each running job', async () => {
    items.set([0, 1, 2].map((i) => job({ title: `Run ${i}`, status: 'Running', node: HERE, startedAt: new Date(NOW - (65 + i) * 1000).toISOString() })));
    const { fixture, el } = await render();
    expect(rows(el).map((r) => text(r.querySelector('.job-list__computer')))).toEqual(Array(3).fill("Ada's MacBook Pro"));
    expect(rows(el).map((r) => text(r.querySelector('.job-list__time')))).toEqual(['1:05', '1:06', '1:07']);

    vi.advanceTimersByTime(1000);
    await fixture.whenStable();
    expect(rows(el).map((r) => text(r.querySelector('.job-list__time')))).toEqual(['1:06', '1:07', '1:08']);
  });

  // L2-036 AC2: a kind filter hides new jobs of other kinds, and the count stays.
  it('keeps a kind filter when new jobs of another kind arrive', async () => {
    items.set([job({ kind: 'review', title: 'Review A' }), job({ kind: 'test', title: 'Test B' })]);
    const { fixture, el } = await render();
    const select = el.querySelector<HTMLSelectElement>('.job-filters__kind select')!;
    select.value = 'review';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(titles(el)).toEqual(['Review A']);
    expect(text(el.querySelector('.job-filters__count'))).toBe('1 job');
    expect(TestBed.inject(Router).url).toBe('/jobs?kind=review');

    items.set([job({ kind: 'implement', title: 'New implement' }), ...items()]);
    await fixture.whenStable();
    expect(titles(el)).toEqual(['Review A']);
    expect(text(el.querySelector('.job-filters__count'))).toBe('1 job');
  });

  // L2-036 AC4: the empty state opens New job.
  it('reads "No jobs yet" with a New job button when there are no jobs', async () => {
    const { el } = await render();
    expect(text(el.querySelector('.empty__title'))).toBe('No jobs yet');
    button(el, 'New job').click();
    expect(TestBed.inject(NewJobDialogState).opened()).toBe(true);
  });

  it('sorts Blocked, Queued, Running, Done, counts each tab and searches by title', async () => {
    items.set([
      job({ title: 'Done one', status: 'Succeeded', startedAt: new Date(NOW - 120_000).toISOString(), completedAt: new Date(NOW - 20_000).toISOString() }),
      job({ title: 'Blocked one', status: 'Blocked', dependsOn: ['x'] }),
      job({ title: 'Running one', status: 'Running', node: HERE, startedAt: new Date(NOW - 5000).toISOString() }),
    ]);
    const { fixture, el } = await render();
    expect(titles(el)).toEqual(['Blocked one', 'Running one', 'Done one']);
    expect(tab(el, 'Done').getAttribute('aria-label')).toBe('Done 1');

    tab(el, 'Running').click();
    await fixture.whenStable();
    expect(titles(el)).toEqual(['Running one']);
    expect(TestBed.inject(Router).url).toBe('/jobs?status=running');

    tab(el, 'All').click();
    const search = el.querySelector<HTMLInputElement>('input[type="search"]')!;
    search.value = 'nothing like it';
    search.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(text(el.querySelector('.empty__title'))).toBe('No jobs match');
    button(el, 'Clear filters').click();
    await fixture.whenStable();
    expect(rows(el).length).toBe(3);
    expect(TestBed.inject(Router).url).toBe('/jobs');
  });

  it('reads filters from the URL', async () => {
    items.set([job({ title: 'deploy it', status: 'Running', node: HERE, startedAt: new Date(NOW).toISOString() }), job({ title: 'deploy later' })]);
    const { el } = await render('/jobs?status=running&q=deploy');
    expect(titles(el)).toEqual(['deploy it']);
    expect(el.querySelector<HTMLInputElement>('input[type="search"]')!.value).toBe('deploy');
  });

  it('opens a job at /jobs/:id and keeps the filters', async () => {
    items.set([job({ jobId: 'j-7', title: 'Open me', kind: 'review' })]);
    const { fixture, el } = await render('/jobs?kind=review');
    el.querySelector<HTMLButtonElement>('.job-list__row')!.click();
    await fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/jobs/j-7?kind=review');
  });

  it('shows loading and error states', async () => {
    state.set('loading');
    const { fixture, el } = await render();
    expect(el.querySelector('[aria-busy="true"]')).not.toBeNull();
    state.set('error');
    await fixture.whenStable();
    expect(text(el.querySelector('[role="alert"] .empty__title'))).toBe("Couldn't load jobs");
    button(el, 'Try again').click();
    expect(load).toHaveBeenCalled();
  });

  // L2-036 AC3: more done jobs than loaded means Show more, and the Done count is the server total.
  it('offers Show more for older done jobs', async () => {
    items.set(Array.from({ length: 50 }, (_, i) => job({ title: `Done ${i}`, status: 'Succeeded' })));
    doneTotal.set(230);
    hasMoreDone.set(true);
    const { el } = await render();
    expect(tab(el, 'Done').getAttribute('aria-label')).toBe('Done 230');
    expect(text(el.querySelector('.jobs-panel__more-count'))).toBe('50 of 230 done jobs shown');
    button(el, 'Show more').click();
    expect(loadMoreDone).toHaveBeenCalled();
  });

  // L2-052: a long list renders only the rows in view.
  it('virtualizes long lists', async () => {
    items.set(Array.from({ length: 1000 }, (_, i) => job({ title: `Job ${i}` })));
    const { el } = await render();
    expect(el.querySelector('cdk-virtual-scroll-viewport')).not.toBeNull();
    expect(rows(el).length).toBeLessThan(100);
    expect(text(el.querySelector('.job-filters__count'))).toBe('1000 jobs');
  });
});
