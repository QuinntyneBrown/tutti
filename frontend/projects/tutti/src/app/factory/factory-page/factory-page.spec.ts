// Traces to: L2-034, L2-036, L2-039, L2-055
import { TestBed } from '@angular/core/testing';
import { buttonNamed, renderApp } from '../../testing/render-app';
import { FakeEventSource } from '../../testing/fake-event-source';
import { JOBS, PEER_ID, at, detail, job, peer } from '../../testing/fixtures';
import { Clock } from '../../core/clock';

const batch = () => new Promise((r) => setTimeout(r, 60));

async function selectActivity(app: Awaited<ReturnType<typeof renderApp>>, value: string) {
  const select = app.el.querySelector<HTMLSelectElement>('select[aria-label="Activity computer"]')!;
  select.value = value;
  select.dispatchEvent(new Event('change'));
  await app.stable();
}

async function ready(jobs = JOBS, url = '/jobs') {
  const app = await renderApp(url);
  TestBed.inject(Clock).now.set(new Date(at(14, 20)).getTime());
  await app.node();
  await app.jobs(jobs);
  return app;
}

describe('Factory page', () => {
  afterEach(() => document.body.replaceChildren());

  it('redirects / to /jobs', async () => {
    const app = await renderApp('/');
    expect(app.router.url).toBe('/jobs');
  });

  // L2-039: /peers is the computers panel on the factory page.
  it('redirects /peers to /jobs', async () => {
    const app = await renderApp('/peers');
    expect(app.router.url).toBe('/jobs');
  });

  // L2-036, L2-055 AC3: Computers, then Jobs over Activity in the factory layout.
  it('lays out the Computers, Jobs and Activity panels', async () => {
    const app = await ready();
    const main = app.el.querySelector('main#main.factory-layout')!;
    expect(main.getAttribute('tabindex')).toBe('-1');
    expect([...main.querySelectorAll('section.panel h2.panel__title')].map((h) => h.textContent?.trim())).toEqual([
      'Computers',
      'Jobs',
      'Activity',
    ]);
    expect(main.querySelector('.factory-layout__side section.panel')).not.toBeNull();
  });

  describe('Computers panel', () => {
    // L2-039 with no peers: this computer alone, from /api/node and the jobs it runs.
    it('shows this computer on a quiet ring and in the table', async () => {
      const app = await ready();
      expect(app.text('app-computers-panel .panel__meta')).toBe('1 of 1 online · 1 running');
      const ring = app.el.querySelector('svg.network-ring')!;
      expect(ring.getAttribute('aria-label')).toBe('Computers in Studio');
      expect(ring.querySelector('.network-ring__readout')?.textContent?.trim()).toBe('No peers found yet');
      expect(ring.querySelector('.network-ring__computer')?.getAttribute('aria-label')).toBe(
        "Ada's MacBook Pro, this computer · running 1",
      );
      const row = app.el.querySelector('.computers-table__row')!;
      expect(row.querySelector('.computers-table__self')?.textContent).toBe('this computer');
      expect(row.querySelector('.computers-table__status')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
        'Running Implement CSV invoice export endpoint',
      );
      expect(row.querySelector('.slots')?.getAttribute('aria-label')).toBe('1 slot busy');
      expect(row.querySelector('.computers-table__cell--latency')?.textContent?.trim()).toBe('local');
      expect(app.text('app-computers-panel .computers-panel__note')).toContain('Other computers will appear here');
    });


    describe('with peers', () => {
      const status = (row: Element) => row.querySelector('.computers-table__status')?.textContent?.replace(/\s+/g, ' ').trim();
      const rows = (app: Awaited<ReturnType<typeof ready>>) => [...app.el.querySelectorAll('.computers-table__row')];

      it('lists this computer and every peer, on the ring and in the table', async () => {
        const app = await ready();
        await app.peers([peer(), peer({ nodeId: '33333333-3333-4333-8333-333333333333', name: "Mira's Mac mini", status: 'offline', lastSeen: at(12, 20) })]);
        expect(app.text('app-computers-panel .panel__meta')).toBe('2 of 3 online · 1 running');
        expect(rows(app).map((r) => r.querySelector('.computers-table__name')?.textContent?.trim())).toEqual([
          "Ada's MacBook Pro", "Kofi's ThinkPad", "Mira's Mac mini",
        ]);
        expect(status(rows(app)[1])).toBe('Idle');
        expect(rows(app)[1].querySelector('.slots')?.getAttribute('aria-label')).toBe('0 of 2 slots busy');
        const ring = app.el.querySelector('svg.network-ring')!;
        expect(ring.querySelector('.network-ring__readout')?.textContent?.trim()).not.toBe('No peers found yet');
        expect(ring.querySelectorAll('.network-ring__computer')).toHaveLength(3);
        expect(app.el.querySelector('app-computers-panel .computers-panel__note')).toBeNull();
      });

      // L2-039 AC1: a peer that goes offline reads "Offline · last seen …" without a reload.
      it('shows a peer going offline with when it was last seen', async () => {
        const app = await ready();
        await app.peers([peer()]);
        expect(status(rows(app)[1])).toBe('Idle');
        FakeEventSource.last.changed('peers');
        await batch();
        await app.peers([peer({ status: 'offline', lastSeen: at(14, 19, 30) })]);
        expect(status(rows(app)[1])).toBe('Offline · last seen 30 s ago');
        expect(app.text('app-computers-panel .panel__meta')).toBe('1 of 2 online · 1 running');
      });

      // L2-039 AC2: the job a peer runs opens its detail drawer.
      it("links a peer's running job to its detail", async () => {
        const app = await ready();
        await app.peers([peer({ freeSlots: 1, runningJobs: ['c3'] })]);
        expect(status(rows(app)[1])).toBe('Running Fix flaky test LedgerSyncTests.Retry');
        expect(rows(app)[1].querySelector('.slots')?.getAttribute('aria-label')).toBe('1 of 2 slots busy');
        buttonNamed(rows(app)[1], 'Fix flaky test LedgerSyncTests.Retry').click();
        await app.stable();
        expect(app.router.url).toBe('/jobs/c3');
      });

      // L2-039 AC3: an incompatible peer says which version and what to do.
      it('explains an incompatible peer', async () => {
        const app = await ready();
        await app.peers([peer({ status: 'incompatible', protocolVersion: 2, totalSlots: 0, freeSlots: 0 })]);
        expect(status(rows(app)[1])).toBe('Incompatible version 2 - update Tutti on this computer');
      });

      // L2-039 AC4: a paused peer is not taking new jobs.
      it('shows a paused peer', async () => {
        const app = await ready();
        await app.peers([peer({ accepting: false })]);
        expect(status(rows(app)[1])).toBe('Paused · not taking new jobs');
      });

      // L2-036 AC6: jobs and activity name the peer that runs them.
      it('names peers in the jobs list and the activity feed', async () => {
        const app = await renderApp('/jobs?node=all');
        TestBed.inject(Clock).now.set(new Date(at(14, 20)).getTime());
        await app.node();
        await app.peers([peer()]);
        await app.jobs(JOBS.map((j) => (j.jobId === 'c3' ? job({ ...j, status: 'Running', node: PEER_ID, startedAt: at(14, 18) }) : j)));
        await selectActivity(app, PEER_ID);
        expect(app.all('app-activity-panel .activity-feed__text').join(' | ')).toContain("Kofi's ThinkPad");
        expect(app.all('app-jobs-panel .job-list__computer').join(' | ')).toContain("Kofi's ThinkPad");
      });
    });

    it('shows skeletons while loading', async () => {
      const app = await renderApp('/jobs');
      expect(app.text('app-computers-panel .panel__meta')).toBe('Loading…');
      expect(app.el.querySelectorAll('app-computers-panel tutti-skeleton').length).toBeGreaterThan(0);
    });
  });

  describe('Jobs panel', () => {
    // L2-036, L2-262: status tabs with counts (including Failed), search, computer filter.
    it('shows the status tabs with counts, the search and the search filter', async () => {
      const app = await ready();
      // L2-262 AC2: default to this computer, excluding peers and unassigned jobs.
      expect(app.el.querySelector<HTMLSelectElement>('.job-filters__computer select')!.selectedOptions[0].textContent?.trim()).toBe('this computer');
      expect(app.all('.job-list__title')).toEqual(['Implement CSV invoice export endpoint', 'Design CSV invoice export']);
      const tabs = [...app.el.querySelectorAll('[role="tab"]')].map((t) => t.getAttribute('aria-label'));
      expect(tabs).toEqual(['All', 'Blocked 1', 'Queued 1', 'Running 1', 'Done 2', 'Failed 1']);
      expect(app.el.querySelector('input[type="search"]')?.getAttribute('aria-label')).toBe('Search jobs');
      const computers = [...app.el.querySelectorAll('.job-filters__computer select option')].map((o) => o.textContent?.trim());
      expect(computers).toEqual(['all computers', 'this computer', 'this computer only jobs', 'external jobs', 'other computers', 'node 22222222']);
    });

    // L2-036 AC1: running rows show the computer and a timer that updates every second.
    it('lists the jobs Blocked, Queued, Running, Done, with a ticking timer on running rows', async () => {
      const app = await ready(JOBS, '/jobs?node=all');
      const rows = app.el.querySelectorAll('.job-list__item');
      expect(rows.length).toBe(5);
      const running = rows[2];
      expect(running.querySelector('.job-list__title')?.textContent).toBe('Implement CSV invoice export endpoint');
      expect(running.querySelector('.job-list__computer')?.textContent?.trim()).toBe("Ada's MacBook Pro");
      expect(running.querySelector('.job-list__time')?.textContent?.trim()).toBe('12:47');

      TestBed.inject(Clock).now.set(new Date(at(14, 20, 1)).getTime());
      await app.stable();
      expect(running.querySelector('.job-list__time')?.textContent?.trim()).toBe('12:48');
    });

    it('filters by status tab and search', async () => {
      const app = await ready(JOBS, '/jobs?node=all');
      buttonNamed(app.el, 'Done 2').click();
      await app.stable();
      expect(app.all('.job-list__title')).toEqual(['Design CSV invoice export', 'Review PR #209: webhook retries']);

      buttonNamed(app.el, 'All').click();
      const select = app.el.querySelector<HTMLInputElement>('input[type="search"]')!;
      select.value = 'test';
      select.dispatchEvent(new Event('input'));
      await app.stable();
      expect(app.all('.job-list__title')).toEqual(['Acceptance tests for CSV invoice export', 'Fix flaky test LedgerSyncTests.Retry']);
      expect(app.router.url).toBe('/jobs?node=all&q=test');

      const search = app.el.querySelector<HTMLInputElement>('input[type="search"]')!;
      search.value = 'flaky';
      search.dispatchEvent(new Event('input'));
      await app.stable();
      expect(app.all('.job-list__title')).toEqual(['Fix flaky test LedgerSyncTests.Retry']);
    });

    // L2-036 AC5.
    it('reads "No jobs match" with Clear filters when nothing matches', async () => {
      const app = await ready(JOBS, '/jobs?node=all');
      const search = app.el.querySelector<HTMLInputElement>('input[type="search"]')!;
      search.value = 'terraform';
      search.dispatchEvent(new Event('input'));
      await app.stable();
      expect(app.el.querySelector('[role="status"] .empty__title')?.textContent).toBe('No jobs match');
      expect(app.text('.empty__text')).toBe('Nothing matches “terraform”.');

      buttonNamed(app.el, 'Clear filters').click();
      await app.stable();
      expect(app.el.querySelectorAll('.job-list__item').length).toBe(5);
      expect(search.value).toBe('');
    });

    // L2-036 AC4.
    it('reads "No jobs yet" with New job when there are no jobs', async () => {
      const app = await ready([]);
      expect(app.text('app-jobs-panel .empty__title')).toBe('No jobs yet');
      expect(buttonNamed(app.el.querySelector('app-jobs-panel')!, 'New job')).toBeTruthy();
    });

    it('shows skeleton rows while loading', async () => {
      const app = await renderApp('/jobs');
      await app.node();
      const loading = app.el.querySelector('app-jobs-panel [aria-busy="true"]')!;
      expect(loading.getAttribute('aria-label')).toBe('Loading jobs');
      expect(loading.querySelectorAll('tutti-skeleton').length).toBeGreaterThan(0);
      expect(app.el.querySelectorAll('app-jobs-panel [role="tab"] .status-tabs__count').length).toBe(0);
    });

    it("says it couldn't load the jobs and tries again", async () => {
      const app = await renderApp('/jobs?node=all');
      await app.node();
      for (const r of app.pending('/api/jobs')) if (!r.cancelled) r.flush(null, { status: 503, statusText: 'Unavailable' });
      await app.stable();
      expect(app.el.querySelector('app-jobs-panel [role="alert"] .empty__title')?.textContent).toBe("Couldn't load jobs");
      buttonNamed(app.el, 'Try again').click();
      await app.jobs();
      expect(app.el.querySelectorAll('.job-list__item').length).toBe(5);
    });


    // L2-034, L2-036 AC2: the board refreshes from the event stream and keeps its filter.
    it('reloads on a jobs change and keeps the search filter', async () => {
      const app = await ready(JOBS, '/jobs?node=all');
      const select = app.el.querySelector<HTMLInputElement>('input[type="search"]')!;
      select.value = 'review';
      select.dispatchEvent(new Event('input'));
      await app.stable();
      expect(app.all('.job-list__title')).toEqual(['Review PR #209: webhook retries']);

      FakeEventSource.last.changed('jobs', 'job:z9');
      await batch();
      await app.jobs([job({ jobId: 'z9', title: 'New from a peer' }), ...JOBS]);
      expect(app.all('.job-list__title')).toEqual(['Review PR #209: webhook retries']);
    });
  });

  describe('Activity panel', () => {
    // L2-036 AC11
    it('starts local, scopes Activity independently and keeps a peer through refresh', async () => {
      const app = await ready();
      const feed = () => app.all('.activity-feed__text').join(' ');
      const rows = app.all('.job-list__title');
      expect(feed()).toContain('Implement CSV');
      expect(feed()).not.toContain('Review PR');
      expect(feed()).not.toContain('Fix flaky');
      // AC6: All computers includes unassigned jobs in newest-first order.
      expect(app.text('app-activity-panel .panel__meta')).toBe('14:20:00');
      await selectActivity(app, 'all');
      const first = app.el.querySelector('.activity-feed__item')!;
      expect(first.querySelector('.activity-feed__time')?.textContent).toBe('14:17:00');
      expect(first.querySelector('.activity-feed__text')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
        'Fix flaky test LedgerSyncTests.Retry queued',
      );
      await selectActivity(app, PEER_ID);
      expect(feed()).toContain('Review PR');
      expect(feed()).not.toContain('Implement CSV');
      expect(app.all('.job-list__title')).toEqual(rows);
      FakeEventSource.last.changed('jobs');
      await batch();
      await app.jobs([...JOBS, job({ jobId: 'new', node: PEER_ID, title: 'Peer update' })]);
      expect(feed()).toContain('Peer update');
      expect(feed()).not.toContain('Implement CSV');
    });

    it('says when there is no activity yet', async () => {
      const app = await ready([]);
      expect(app.text('app-activity-panel .empty__title')).toBe('No activity yet');
    });
  });

  describe('Job page', () => {
    // L2-063 AC7, L2-038: a row opens the job's own page at /jobs/:id; Jobs returns to the list, still filtered.
    it('opens the job\'s page from a row and returns to the list as it was', async () => {
      const app = await renderApp('/jobs?status=running');
      TestBed.inject(Clock).now.set(new Date(at(14, 20)).getTime());
      await app.node();
      await app.jobs(JOBS);
      expect(app.all('.job-list__title')).toEqual(['Implement CSV invoice export endpoint']);
      app.el.querySelector<HTMLButtonElement>('.job-list__row')!.click();
      await app.stable();
      expect(app.router.url).toBe('/jobs/b2?status=running');
      await app.detail(detail({ jobId: 'b2' }), [], ['Cloned ledger-api']);

      expect(app.el.querySelector('main#main.factory-layout')).toBeNull();
      expect(app.el.querySelector('tutti-top-bar')).toBeNull();
      const page = app.el.querySelector('app-job-detail tutti-page-layout')!;
      expect(page.querySelector('main#main h1')?.textContent?.trim()).toBe('Implement CSV invoice export endpoint');
      expect(page.querySelector('.job-detail__eyebrow tutti-status-label')?.textContent?.trim()).toBe('Running');
      expect([...page.querySelectorAll('.job-detail__actions button')].map((b) => b.textContent?.trim())).toEqual(['Create follow-up', 'Cancel job']);
      expect(page.querySelector('dl')?.textContent).toContain('Sent by');
      expect(page.querySelector('h2.output-log__title')?.textContent?.trim()).toBe('Live output');

      const back = page.querySelector<HTMLAnchorElement>('a.page-layout__back')!;
      expect(back.getAttribute('href')).toBe('/jobs?status=running');
      back.click();
      await app.stable();
      expect(app.router.url).toBe('/jobs?status=running');
      expect(app.el.querySelector('app-job-detail')).toBeNull();
      expect(app.el.querySelector('main#main.factory-layout')).not.toBeNull();
      expect(app.el.querySelector('[role="tab"][aria-selected="true"]')?.textContent).toContain('Running');
      expect(app.all('.job-list__title')).toEqual(['Implement CSV invoice export endpoint']);
    });

    // L2-038 AC4: an unknown id is a "Job not found" page with a link back to /jobs.
    it('shows Job not found for an unknown id, with a way back to the jobs', async () => {
      const app = await renderApp('/jobs/zz');
      await app.node();
      await app.jobs();
      app.pending('/api/jobs/zz').forEach((r) => r.flush({ title: 'Job not found' }, { status: 404, statusText: 'Not Found' }));
      await app.stable();
      expect(app.text('tutti-error-page h1')).toBe('Job not found');
      buttonNamed(app.el, 'Back to jobs').click();
      await app.stable();
      expect(app.router.url).toBe('/jobs');
      await app.jobs();
      expect(app.el.querySelector('main#main.factory-layout')).not.toBeNull();
    });
  });

  // L2-037: New job opens from the header and from the empty state.
  it('opens the New job dialog from the header', async () => {
    const app = await ready();
    buttonNamed(app.el.querySelector('tutti-top-bar')!, 'New job').click();
    await app.stable();
    await new Promise((r) => setTimeout(r));
    await app.stable();
    const dialog = app.el.querySelector('app-new-job-dialog [role="dialog"]')!;
    expect(dialog.querySelector('.dialog__title')?.textContent?.trim()).toBe('New job');
    buttonNamed(dialog, 'Cancel').click();
    await app.stable();
    expect(app.el.querySelector('app-new-job-dialog [role="dialog"]')).toBeNull();
  });

  // The node service is down: the shell stays and the body says so.
  it("shows that Tutti isn't running when this computer doesn't answer, and retries", async () => {
    const app = await renderApp('/jobs');
    app.pending('/api/node').forEach((r) => r.flush(null, { status: 503, statusText: 'Unavailable' }));
    await app.stable();
    expect(app.text('tutti-error-page h1')).toBe("Tutti isn't running");
    expect(document.activeElement).toBe(app.el.querySelector('tutti-error-page h1'));
    buttonNamed(app.el, 'Try again').click();
    await app.node();
    await app.jobs();
    expect(app.el.querySelector('tutti-error-page')).toBeNull();
    expect(app.el.querySelector('main#main.factory-layout')).not.toBeNull();
  });
});
