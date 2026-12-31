// Traces to: L2-036, L2-052, L2-063 (AC1, AC4, AC5), L2-061 AC4
import { TestBed } from '@angular/core/testing';
import { computed, signal } from '@angular/core';
import { Router, provideRouter } from '@angular/router';
import { JobsPanel } from './jobs-panel';
import { JobSummary, JobsStore } from '../../core/jobs-store';
import { ClientTokensStore, type ClientTokenInfo as ClientToken } from '../../core/client-tokens';
import { NewJobDialogState } from '../../core/new-job-dialog-state';
import { NodeInfoStore } from '../../core/node-info';

const HERE = '11111111-1111-1111-1111-111111111111';
const NOW = new Date('2026-12-19T14:20:00Z').getTime();

function job(over: Partial<JobSummary>): JobSummary {
  return {
    jobId: crypto.randomUUID(), title: 'A job', priority: 'normal', status: 'Queued', node: null,
    attemptCount: 0, maxAttempts: 3, cancelRequested: false, reason: null, createdAt: new Date(NOW - 60_000).toISOString(),
    startedAt: null, completedAt: null, dependsOn: [], ...over,
  };
}

describe('JobsPanel', () => {
  const items = signal<JobSummary[]>([]);
  const state = signal<'idle' | 'loading' | 'ready' | 'error'>('ready');
  const load = vi.fn();
  const doneTotal = signal(0);
  const failedTotal = signal(0);
  const hasMoreDone = signal(false);
  const hasMoreFailed = signal(false);
  const loadMoreDone = vi.fn();
  const loadMoreFailed = vi.fn();
  const selectNode = vi.fn();
  const loadMoreNodeDone = vi.fn();
  const loadMoreNodeFailed = vi.fn();
  const activeItems = computed(() => items().filter((j) => j.status === 'Blocked' || j.status === 'Queued' || j.status === 'Running'));
  const failedItems = computed(() => items().filter((j) => j.status === 'Failed'));
  const tokens = signal<ClientToken[]>([]);
  const loadTokens = vi.fn();

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
    vi.setSystemTime(NOW);
    items.set([]);
    state.set('ready');
    load.mockReset();
    doneTotal.set(0);
    failedTotal.set(0);
    hasMoreDone.set(false);
    hasMoreFailed.set(false);
    loadMoreDone.mockReset();
    loadMoreFailed.mockReset();
    selectNode.mockReset();
    loadMoreNodeDone.mockReset();
    loadMoreNodeFailed.mockReset();
    tokens.set([]);
    loadTokens.mockReset();
    TestBed.configureTestingModule({
      imports: [JobsPanel],
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        {
          provide: JobsStore,
          useValue: {
            items,
            activeItems,
            failedItems,
            state,
            total: signal(0),
            load,
            doneTotal,
            failedTotal,
            hasMoreDone,
            hasMoreFailed,
            loadMoreDone,
            loadMoreFailed,
            nodeDone: signal(null),
            nodeDoneTotal: signal(0),
            hasMoreNodeDone: signal(false),
            nodeFailed: signal(null),
            nodeFailedTotal: signal(0),
            hasMoreNodeFailed: signal(false),
            selectNode,
            loadMoreNodeDone,
            loadMoreNodeFailed,
          },
        },
        { provide: ClientTokensStore, useValue: { tokens, load: loadTokens } },
        { provide: NodeInfoStore, useValue: { node: signal({ nodeId: HERE, name: "Ada's MacBook Pro" }), state: signal('ready') } },
      ],
    });
  });

  afterEach(() => {
    vi.useRealTimers();
    document.body.replaceChildren();
  });

  async function render(url = '/jobs?node=all') {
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

  // L2-309 AC2
  it('shows a resolved GitHub target on the row without a category column', async () => {
    items.set([job({ targetRepository: 'acme/ledger' })]);
    const { el } = await render();
    expect(el.querySelector('.job-list__row')?.textContent).toContain('acme/ledger');
    expect(el.textContent).not.toContain('Kind');
  });

  // L2-036 AC2: a search hides nonmatching new jobs, and the count stays.
  it('keeps a search when new jobs arrive', async () => {
    items.set([job({ title: 'Review A' }), job({ title: 'Test B' })]);
    const { fixture, el } = await render('/jobs?node=all&q=Review');
    await fixture.whenStable();
    expect(titles(el)).toEqual(['Review A']);
    expect(text(el.querySelector('.job-filters__count'))).toBe('1 job');
    expect(TestBed.inject(Router).url).toBe('/jobs?node=all&q=Review');

    items.set([job({ title: 'New implement' }), ...items()]);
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

  // L2-036 AC10: Blocked, Queued, Running, Done; Done sorted newest completed first.
  it('sorts Blocked, Queued, Running, Done (newest completed first in Done), counts each tab and searches by title', async () => {
    items.set([
      job({ title: 'Done earlier', status: 'Succeeded', createdAt: new Date(NOW - 10_000).toISOString(), startedAt: new Date(NOW - 9_000).toISOString(), completedAt: new Date(NOW - 80_000).toISOString() }),
      job({ title: 'Done latest', status: 'Succeeded', createdAt: new Date(NOW - 300_000).toISOString(), startedAt: new Date(NOW - 120_000).toISOString(), completedAt: new Date(NOW - 20_000).toISOString() }),
      job({ title: 'Blocked one', status: 'Blocked', dependsOn: ['x'] }),
      job({ title: 'Running one', status: 'Running', node: HERE, startedAt: new Date(NOW - 5000).toISOString() }),
    ]);
    const { fixture, el } = await render();
    expect(titles(el)).toEqual(['Blocked one', 'Running one', 'Done latest', 'Done earlier']);
    expect(tab(el, 'Done').getAttribute('aria-label')).toBe('Done 2');

    tab(el, 'Working').click();
    await fixture.whenStable();
    expect(titles(el)).toEqual(['Blocked one', 'Running one']);
    expect(TestBed.inject(Router).url).toBe('/jobs?node=all&status=running');

    tab(el, 'All').click();
    const search = el.querySelector<HTMLInputElement>('input[type="search"]')!;
    search.value = 'nothing like it';
    search.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(text(el.querySelector('.empty__title'))).toBe('No jobs match');
    button(el, 'Clear filters').click();
    await fixture.whenStable();
    expect(rows(el).length).toBe(4);
    expect(TestBed.inject(Router).url).toBe('/jobs?node=all');
  });

  it('reads filters from the URL', async () => {
    items.set([job({ title: 'deploy it', status: 'Running', node: HERE, startedAt: new Date(NOW).toISOString() }), job({ title: 'deploy later' })]);
    const { el } = await render('/jobs?node=all&status=running&q=deploy');
    expect(titles(el)).toEqual(['deploy later', 'deploy it']);
    expect(el.querySelector<HTMLInputElement>('input[type="search"]')!.value).toBe('deploy');
  });

  it('opens a job at /jobs/:id and keeps the filters', async () => {
    items.set([job({ jobId: 'j-7', title: 'Review me' })]);
    const { fixture, el } = await render('/jobs?node=all&q=Review');
    el.querySelector<HTMLButtonElement>('.job-list__row')!.click();
    await fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/jobs/j-7?node=all&q=Review');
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

  describe('who sent each job', () => {
    const INVOICE = { id: 'c-invoice', name: 'Invoice bot', kind: 'cli' as const };
    const PHONE = { id: 'c-phone', name: 'Phone app', kind: 'web' as const };
    const repository = { url: 'https://github.com/acme/ledger-api.git', ref: 'main' };
    const token = (over: Partial<ClientToken>): ClientToken => ({
      id: 'c-x', name: 'x', prefix: 'abcd', createdAt: new Date(NOW).toISOString(), lastUsedAt: null, revokedAt: null, allowedOrigins: [], ...over,
    });
    const select = (el: HTMLElement) => el.querySelector<HTMLSelectElement>('.job-filters__sender select');
    async function choose(fixture: { whenStable(): Promise<unknown> }, el: HTMLElement, value: string) {
      const s = select(el)!;
      s.value = value;
      s.dispatchEvent(new Event('change'));
      await fixture.whenStable();
    }
    function mixed() {
      items.set([
        job({ title: 'Export invoices', client: INVOICE, repository }),
        job({ title: 'Photo upload', client: PHONE, repository, status: 'Succeeded', completedAt: new Date(NOW).toISOString() }),
        job({ title: 'From the app', repository }),
      ]);
    }

    // L2-063 AC1, L2-061 AC4: the row shows the client's icon and name before the repository, revoked or not.
    it("shows the client's icon and name before the repository", async () => {
      mixed();
      const { el } = await render();
      const row = (title: string) => rows(el).find((r) => text(r.querySelector('.job-list__title')) === title)!;
      expect(text(row('Export invoices').querySelector('.job-list__sub'))).toBe('From Invoice bot · ledger-api@main · queued 1 min');
      expect(row('Export invoices').querySelector('.job-list__sender-icon')?.getAttribute('data-icon')).toBe('terminal');
      expect(text(row('Photo upload').querySelector('.job-list__sub'))).toBe('From Phone app · ledger-api@main');
      expect(row('Photo upload').querySelector('.job-list__sender-icon')?.getAttribute('data-icon')).toBe('app-window');
      expect(text(row('From the app').querySelector('.job-list__sub'))).toBe('ledger-api@main · queued 1 min');
    });

    // L2-063 AC4: Sent by lists all senders, the Tutti app and each client; it filters the list and lives in the URL.
    it('filters by sender: one client, or jobs queued in the Tutti app', async () => {
      mixed();
      tokens.set([token({ id: INVOICE.id, name: 'Invoice bot' }), token({ id: 'c-old', name: 'Old CLI', revokedAt: new Date(NOW).toISOString() })]);
      const { fixture, el } = await render();
      expect(loadTokens).toHaveBeenCalledWith(true);
      expect(text(el.querySelector('.job-filters__sender .job-filters__field-label'))).toBe('Sent by');
      expect([...select(el)!.options].map((o) => o.textContent?.trim())).toEqual(['all senders', 'Tutti app', 'Invoice bot', 'Phone app']);

      await choose(fixture, el, INVOICE.id);
      expect(titles(el)).toEqual(['Export invoices']);
      expect(TestBed.inject(Router).url).toBe(`/jobs?node=all&sender=${INVOICE.id}`);

      await choose(fixture, el, 'app');
      expect(titles(el)).toEqual(['From the app']);
      expect(TestBed.inject(Router).url).toBe('/jobs?node=all&sender=app');
    });

    // L2-063 AC4: a sender with nothing listed reads "Nothing from <client> right now." with Clear filters.
    it('says when nothing from that sender is listed, and clears the filters', async () => {
      items.set([job({ title: 'Photo upload', client: PHONE, repository })]);
      tokens.set([token({ id: INVOICE.id, name: 'Invoice bot' })]);
      const { fixture, el } = await render(`/jobs?node=all&sender=${INVOICE.id}`);
      expect(select(el)!.value).toBe(INVOICE.id);
      expect(text(el.querySelector('.empty__title'))).toBe('No jobs match');
      expect(text(el.querySelector('.empty__text'))).toBe('Nothing from Invoice bot right now.');

      tab(el, 'Working').click();
      await fixture.whenStable();
      expect(text(el.querySelector('.empty__text'))).toBe('Nothing working from Invoice bot right now.');
      await choose(fixture, el, 'app');
      expect(text(el.querySelector('.empty__text'))).toBe('Nothing working in the Tutti app right now.');

      button(el, 'Clear filters').click();
      await fixture.whenStable();
      expect(titles(el)).toEqual(['Photo upload']);
      expect(TestBed.inject(Router).url).toBe('/jobs?node=all');
    });

    it('words the other filters the same way', async () => {
      items.set([job({ title: 'Export invoices', client: INVOICE })]);
      const { fixture, el } = await render('/jobs?node=all&q=test');
      expect(text(el.querySelector('.empty__text'))).toBe('Nothing matches “test”.');
      const search = el.querySelector<HTMLInputElement>('input[type="search"]')!;
      search.value = 'terraform';
      search.dispatchEvent(new Event('input'));
      await fixture.whenStable();
      expect(text(el.querySelector('.empty__text'))).toBe('Nothing matches “terraform”.');
    });

    // L2-063 AC5: no listed job came from a client, so there is no Sent by filter, whatever the URL says.
    it('has no Sent by filter when no listed job came from a client', async () => {
      items.set([job({ title: 'From the app' })]);
      tokens.set([token({ id: INVOICE.id, name: 'Invoice bot' })]);
      const { el } = await render(`/jobs?node=all&sender=${INVOICE.id}`);
      expect(el.querySelector('.job-filters__sender')).toBeNull();
      expect(titles(el)).toEqual(['From the app']);
    });
  });
});
