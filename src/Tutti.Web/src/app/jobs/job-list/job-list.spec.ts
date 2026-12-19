// Traces to: L2-036
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { JobList } from './job-list';
import { JobSummary, JobsStore } from '../../core/jobs-store';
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

describe('JobList', () => {
  const items = signal<JobSummary[]>([]);
  const state = signal<'idle' | 'loading' | 'ready' | 'error'>('ready');
  const load = vi.fn();
  const doneTotal = signal(0);
  const hasMoreDone = signal(false);
  const loadMoreDone = vi.fn();

  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(NOW);
    history.replaceState(null, '', '/');
    items.set([]);
    state.set('ready');
    load.mockReset();
    doneTotal.set(0);
    hasMoreDone.set(false);
    loadMoreDone.mockReset();
    TestBed.configureTestingModule({
      imports: [JobList],
      providers: [
        { provide: JobsStore, useValue: { items, state, total: signal(0), load, doneTotal, hasMoreDone, loadMoreDone } },
        { provide: NodeInfoStore, useValue: { node: signal({ nodeId: HERE, name: "Ada's MacBook Pro" }), state: signal('ready') } },
      ],
    });
  });

  afterEach(() => vi.useRealTimers());

  function render() {
    const fixture = TestBed.createComponent(JobList);
    fixture.autoDetectChanges();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }
  const rows = (el: HTMLElement) => [...el.querySelectorAll<HTMLElement>('.job-row')];
  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  // L2-036 AC1: running rows show their computer and a timer that ticks every second.
  it('shows the computer and a running timer for each running job', () => {
    items.set([0, 1, 2].map((i) => job({ title: `Run ${i}`, status: 'Running', node: HERE, startedAt: new Date(NOW - (65 + i) * 1000).toISOString() })));
    const { fixture, el } = render();
    expect(rows(el).map((r) => text(r.querySelector('.job-row__computer')))).toEqual(Array(3).fill("Ada's MacBook Pro"));
    expect(rows(el).map((r) => text(r.querySelector('.job-row__time')))).toEqual(['1:05', '1:06', '1:07']);

    vi.advanceTimersByTime(1000);
    fixture.detectChanges();
    expect(rows(el).map((r) => text(r.querySelector('.job-row__time')))).toEqual(['1:06', '1:07', '1:08']);
  });

  // L2-036 AC2: a kind filter hides new jobs of other kinds, and the count stays.
  it('keeps a kind filter when new jobs of another kind arrive', () => {
    items.set([job({ kind: 'review', title: 'Review A' }), job({ kind: 'test', title: 'Test B' })]);
    const { fixture, el } = render();
    const select = el.querySelector<HTMLSelectElement>('select.job-search__kind')!;
    select.value = 'review';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(rows(el).map((r) => text(r.querySelector('.job-row__title')))).toEqual(['Review A']);
    expect(text(el.querySelector('.job-search__count'))).toBe('1 job');
    expect(location.search).toContain('kind=review');

    items.set([job({ kind: 'implement', title: 'New implement' }), ...items()]);
    fixture.detectChanges();
    expect(rows(el).map((r) => text(r.querySelector('.job-row__title')))).toEqual(['Review A']);
    expect(text(el.querySelector('.job-search__count'))).toBe('1 job');
  });

  // L2-036 AC4: the empty state.
  it('reads "No jobs yet" with a New job button when there are no jobs', () => {
    const { fixture, el } = render();
    const opened = vi.fn();
    fixture.componentInstance.newJob.subscribe(opened);
    expect(text(el.querySelector('.factory__notice-title'))).toBe('No jobs yet');
    el.querySelector<HTMLButtonElement>('.factory__notice button')!.click();
    expect(opened).toHaveBeenCalled();
  });

  it('groups by status tab with counts and searches by title', () => {
    items.set([
      job({ title: 'Done one', status: 'Succeeded', startedAt: new Date(NOW - 120_000).toISOString(), completedAt: new Date(NOW - 20_000).toISOString() }),
      job({ title: 'Blocked one', status: 'Blocked', dependsOn: ['x'] }),
      job({ title: 'Running one', status: 'Running', node: HERE, startedAt: new Date(NOW - 5000).toISOString() }),
    ]);
    const { fixture, el } = render();
    expect(rows(el).map((r) => text(r.querySelector('.job-row__title')))).toEqual(['Blocked one', 'Running one', 'Done one']);
    expect(text(el.querySelector('[role="tab"][data-status="done"] .status-tabs__count'))).toBe('1');
    expect(text(rows(el)[2].querySelector('.job-row__time'))).toBe('1:40');

    el.querySelector<HTMLButtonElement>('[role="tab"][data-status="running"]')!.click();
    fixture.detectChanges();
    expect(rows(el).map((r) => text(r.querySelector('.job-row__title')))).toEqual(['Running one']);

    el.querySelector<HTMLButtonElement>('[role="tab"][data-status="all"]')!.click();
    const search = el.querySelector<HTMLInputElement>('input.job-search__input')!;
    search.value = 'nothing like it';
    search.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(text(el.querySelector('.factory__notice-title'))).toBe('No jobs match');
    el.querySelector<HTMLButtonElement>('.factory__notice button')!.click();
    fixture.detectChanges();
    expect(rows(el).length).toBe(3);
  });

  it('reads filters from the URL', () => {
    history.replaceState(null, '', '/?status=running&q=deploy');
    items.set([job({ title: 'deploy it', status: 'Running', node: HERE, startedAt: new Date(NOW).toISOString() }), job({ title: 'deploy later' })]);
    const { el } = render();
    expect(rows(el).map((r) => text(r.querySelector('.job-row__title')))).toEqual(['deploy it']);
    expect(el.querySelector<HTMLInputElement>('input.job-search__input')!.value).toBe('deploy');
  });

  it('shows loading and error states', () => {
    state.set('loading');
    const { fixture, el } = render();
    expect(el.querySelector('[aria-busy="true"]')).not.toBeNull();
    state.set('error');
    fixture.detectChanges();
    expect(text(el.querySelector('[role="alert"] .factory__notice-title'))).toBe("Couldn't load jobs");
    el.querySelector<HTMLButtonElement>('[role="alert"] button')!.click();
    expect(load).toHaveBeenCalled();
  });

  // L2-036 AC3: more than the loaded done jobs means a Show more button, and the Done count is the total.
  it('offers Show more for older done jobs', () => {
    items.set(Array.from({ length: 50 }, (_, i) => job({ title: `Done ${i}`, status: 'Succeeded' })));
    doneTotal.set(230);
    hasMoreDone.set(true);
    const { el } = render();
    expect(text(el.querySelector('[role="tab"][data-status="done"] .status-tabs__count'))).toBe('230');
    el.querySelector<HTMLButtonElement>('button.job-list__more')!.click();
    expect(loadMoreDone).toHaveBeenCalled();
  });

  // L2-052: a long list renders only the rows in view.
  it('virtualizes long lists', () => {
    items.set(Array.from({ length: 1000 }, (_, i) => job({ title: `Job ${i}` })));
    const { el } = render();
    expect(el.querySelector('cdk-virtual-scroll-viewport')).not.toBeNull();
    expect(rows(el).length).toBeLessThan(100);
    expect(text(el.querySelector('.job-search__count'))).toBe('1000 jobs');
  });
});
