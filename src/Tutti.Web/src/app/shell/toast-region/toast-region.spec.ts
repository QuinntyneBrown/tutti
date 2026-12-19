// Traces to: L2-037
import { TestBed } from '@angular/core/testing';
import { ToastRegion } from './toast-region';
import { Toasts } from '../../core/toasts';

describe('ToastRegion', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ imports: [ToastRegion] });
  });
  afterEach(() => vi.useRealTimers());

  it('shows a toast with a link to the job, and dismisses it after a while', () => {
    const fixture = TestBed.createComponent(ToastRegion);
    fixture.autoDetectChanges();
    const el = fixture.nativeElement as HTMLElement;
    TestBed.inject(Toasts).show({ tone: 'success', title: 'Job queued', text: '“Add CSV export”', link: { label: 'View job', jobId: 'j-1' } });
    fixture.detectChanges();
    expect(el.querySelector('[role="status"][aria-live="polite"]')).not.toBeNull();
    expect(el.querySelector('.toast__title')!.textContent).toBe('Job queued');
    expect(el.querySelector<HTMLAnchorElement>('a.toast__action')!.getAttribute('href')).toBe('?job=j-1');
    vi.advanceTimersByTime(8000);
    fixture.detectChanges();
    expect(el.querySelector('.toast')).toBeNull();
  });

  it('dismisses on the close button', () => {
    const fixture = TestBed.createComponent(ToastRegion);
    fixture.autoDetectChanges();
    const el = fixture.nativeElement as HTMLElement;
    TestBed.inject(Toasts).show({ tone: 'info', title: 'Hello' });
    fixture.detectChanges();
    el.querySelector<HTMLButtonElement>('.toast .close')!.click();
    fixture.detectChanges();
    expect(el.querySelector('.toast')).toBeNull();
  });
});
