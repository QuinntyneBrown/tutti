// Traces to: L2-034, L2-056
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { buttonNamed, renderApp, type RenderedApp } from '../testing/render-app';
import { JOBS, PEER_ID, at, job } from '../testing/fixtures';
import { FakeEventSource } from '../testing/fake-event-source';
import { LiveAnnouncer } from './live-announcer';
import type { JobSummary } from './jobs-store';

/** The jobs list changes on the stream and reloads with `next`. */
async function change(app: RenderedApp, next: JobSummary[]) {
  FakeEventSource.last.changed('jobs');
  await new Promise((r) => setTimeout(r, 60));
  await app.jobs(next);
}
const update = (over: Record<string, Partial<JobSummary>>) =>
  JOBS.map((j) => (over[j.jobId] ? job({ ...j, ...over[j.jobId] }) : j));

const toasts = (app: RenderedApp) =>
  [...app.el.querySelectorAll('tutti-toast-region tutti-toast')].map((t) => ({
    tone: [...t.classList].find((c) => c.startsWith('toast--'))?.slice('toast--'.length),
    title: t.querySelector('.toast__title')?.textContent?.trim(),
    text: t.querySelector('.toast__text')?.textContent?.trim(),
    action: t.querySelector('.toast__action')?.textContent?.trim(),
  }));

describe('Job toasts', () => {
  afterEach(() => {
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  async function ready() {
    const app = await renderApp('/jobs');
    await app.node();
    await app.jobs(JOBS);
    return app;
  }

  it('raises no toasts for the jobs the page first loads', async () => {
    const app = await ready();
    expect(toasts(app)).toEqual([]);
  });

  // Issue 027: started, succeeded and cancelled raise toasts that stack, each with an action to open the job.
  it('raises a toast when a job starts, succeeds or is cancelled, stacked', async () => {
    const app = await ready();
    await change(app, update({
      a1: { status: 'Cancelled', reason: 'cancelled by Ada' },
      b2: { status: 'Succeeded', completedAt: at(14, 24, 15) },
      c3: { status: 'Running', node: PEER_ID, startedAt: at(14, 20) },
    }));
    // In the order the jobs list holds them: active jobs first.
    expect(toasts(app)).toEqual([
      { tone: 'info', title: 'Job started', text: 'Fix flaky test LedgerSyncTests.Retry is running on node 22222222.', action: 'View job' },
      { tone: 'info', title: 'Job cancelled', text: 'Acceptance tests for CSV invoice export', action: 'View job' },
      { tone: 'success', title: 'Job succeeded', text: 'Implement CSV invoice export endpoint · 17m 02s', action: 'View result' },
    ]);
  });

  it('raises a failure toast that stays and opens the job', async () => {
    const app = await ready();
    await change(app, update({ b2: { status: 'Failed', reason: 'exit code 1', completedAt: at(14, 24) } }));
    expect(toasts(app)).toEqual([
      { tone: 'danger', title: 'Job failed', text: "Implement CSV invoice export endpoint exited with code 1 on Ada's MacBook Pro.", action: 'View output' },
    ]);
    buttonNamed(app.el.querySelector('tutti-toast-region')!, 'View output').click();
    await app.stable();
    expect(app.router.url).toBe('/jobs/b2');
    expect(toasts(app)).toEqual([]);
  });

  // L2-056 AC3: the toasts are not read out one by one; the live region speaks the batch at most every 2 s.
  it('leaves announcing to the batched live region', async () => {
    const app = await ready();
    await change(app, update({ b2: { status: 'Succeeded', completedAt: at(14, 24, 15) }, c3: { status: 'Running', node: PEER_ID } }));
    const shown = [...app.el.querySelectorAll('tutti-toast-region tutti-toast')];
    expect(shown).toHaveLength(2);
    for (const t of shown) expect(t.getAttribute('aria-live')).toBe('off');
    TestBed.inject(LiveAnnouncer).flush();
    await app.stable();
    expect(app.text('.app__live')).toBe(
      '2 jobs changed: Fix flaky test LedgerSyncTests.Retry is running; Implement CSV invoice export endpoint succeeded',
    );
  });
});
