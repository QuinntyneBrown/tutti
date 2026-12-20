// Traces to: design system notifications pattern (success and info dismiss after 6 s and pause on
// hover and focus; failures stay until dismissed), L2-037 AC1 (toast with a link to the job).
import { TestBed } from '@angular/core/testing';
import { TOAST_DURATION_MS, ToastService } from './toast.service';

describe('ToastService', () => {
  let service: ToastService;
  beforeEach(() => {
    vi.useFakeTimers();
    service = TestBed.inject(ToastService);
  });
  afterEach(() => vi.useRealTimers());

  it('shows toasts in order, newest last, info by default', () => {
    service.show({ title: 'Job queued' });
    service.show({ tone: 'success', title: 'Job succeeded', text: 'Design CSV invoice export · 17m 02s' });
    expect(service.toasts().map((t) => t.title)).toEqual(['Job queued', 'Job succeeded']);
    expect(service.toasts()[0].tone).toBe('info');
  });

  it('announces toasts unless told the page announces them itself', () => {
    service.show({ title: 'Job queued' });
    service.show({ title: 'Job started', announce: false });
    expect(service.toasts().map((t) => t.announce)).toEqual([true, false]);
  });

  it('dismisses success and info after 6 s', () => {
    expect(TOAST_DURATION_MS).toBe(6000);
    service.show({ tone: 'success', title: 'Job succeeded' });
    vi.advanceTimersByTime(5999);
    expect(service.toasts()).toHaveLength(1);
    vi.advanceTimersByTime(1);
    expect(service.toasts()).toHaveLength(0);
  });

  it('keeps failures until dismissed', () => {
    const ref = service.show({ tone: 'danger', title: 'Job failed' });
    vi.advanceTimersByTime(60_000);
    expect(service.toasts()).toHaveLength(1);
    ref.dismiss();
    expect(service.toasts()).toHaveLength(0);
  });

  it('pauses the timer while hovered or focused and resumes with the time left', () => {
    const ref = service.show({ title: 'Job started' });
    vi.advanceTimersByTime(4000);
    service.pause(ref.id);
    vi.advanceTimersByTime(10_000);
    expect(service.toasts()).toHaveLength(1);
    service.resume(ref.id);
    vi.advanceTimersByTime(1999);
    expect(service.toasts()).toHaveLength(1);
    vi.advanceTimersByTime(1);
    expect(service.toasts()).toHaveLength(0);
  });

  it('runs the action and dismisses the toast', () => {
    const opened: string[] = [];
    const ref = service.show({ title: 'Job queued', action: 'View job', onAction: () => opened.push('a41c') });
    service.act(ref.id);
    expect(opened).toEqual(['a41c']);
    expect(service.toasts()).toHaveLength(0);
  });

  it('clears every toast', () => {
    service.show({ title: 'One' });
    service.show({ tone: 'danger', title: 'Two' });
    service.clear();
    expect(service.toasts()).toHaveLength(0);
  });
});
