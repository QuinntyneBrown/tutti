// Traces to: L2-265 (every toast dismisses itself after 5 s and pauses on hover and focus).
import { TestBed } from '@angular/core/testing';
import { ToastService } from '@tutti/components';
import { JOBS, at, job } from './testing/fixtures';
import { FakeEventSource } from './testing/fake-event-source';
import { renderApp } from './testing/render-app';

describe('Toast lifetime', () => {
  afterEach(() => {
    vi.useRealTimers();
    TestBed.inject(ToastService).clear();
    document.body.replaceChildren();
  });

  /** Fails a job with the clock faked from just before the toast appears; real time still drives Angular. */
  async function failed() {
    const app = await renderApp('/jobs');
    await app.node();
    await app.jobs(JOBS);
    vi.useFakeTimers({ shouldAdvanceTime: true });
    FakeEventSource.last.changed('jobs');
    await vi.advanceTimersByTimeAsync(60);
    await app.jobs(JOBS.map((j) => (j.jobId === 'b2' ? job({ ...j, status: 'Failed', reason: 'exit code 1', completedAt: at(14, 24) }) : j)));
    const titles = () => [...app.el.querySelectorAll('tutti-toast-region .toast__title')].map((t) => t.textContent?.trim());
    expect(titles()).toEqual(['Done · Historical error']);
    const toast = app.el.querySelector<HTMLElement>('tutti-toast-region tutti-toast')!;
    const wait = async (ms: number) => {
      await vi.advanceTimersByTimeAsync(ms);
      await app.stable();
    };
    return { toast, titles, wait };
  }

  // L2-265 AC1.
  it('removes a Done · Historical error toast after 5 seconds', async () => {
    const { titles, wait } = await failed();
    await wait(4000);
    expect(titles()).toHaveLength(1);
    await wait(1000);
    expect(titles()).toEqual([]);
  });

  // L2-265 AC2.
  it.each([
    ['hovered', new MouseEvent('mouseenter'), new MouseEvent('mouseleave')],
    ['focused', new FocusEvent('focusin', { bubbles: true }), new FocusEvent('focusout', { bubbles: true })],
  ])('keeps a Done · Historical error toast while it is %s, then gives it the time left', async (_, enter, leave) => {
    const { toast, titles, wait } = await failed();
    await wait(3000);
    toast.dispatchEvent(enter);
    await wait(20_000);
    expect(titles()).toHaveLength(1);
    toast.dispatchEvent(leave);
    await wait(1000);
    expect(titles()).toHaveLength(1);
    await wait(1000);
    expect(titles()).toEqual([]);
  });
});
