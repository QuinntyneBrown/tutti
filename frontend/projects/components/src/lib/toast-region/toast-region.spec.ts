// Traces to: design system toast page (polite live region, fixed stack; dismiss and action wired to
// the service; hover and focus pause the timer).
import { TestBed } from '@angular/core/testing';
import { ToastRegion } from './toast-region';
import { ToastService } from '../toast/toast.service';

async function render() {
  const fixture = TestBed.createComponent(ToastRegion);
  const service = TestBed.inject(ToastService);
  await fixture.whenStable();
  return { fixture, service, el: fixture.nativeElement as HTMLElement };
}

describe('ToastRegion', () => {
  it('is a polite live region holding the service toasts', async () => {
    const { el, fixture, service } = await render();
    expect(el.classList).toContain('toast-region');
    expect(el.getAttribute('aria-live')).toBe('polite');
    service.show({ tone: 'success', title: 'Job queued', action: 'View job' });
    service.show({ tone: 'danger', title: 'Job failed' });
    await fixture.whenStable();
    const toasts = el.querySelectorAll('.toast');
    expect(toasts).toHaveLength(2);
    expect(toasts[1].classList).toContain('toast--danger');
  });

  it('removes a toast when dismissed and runs its action', async () => {
    const { el, fixture, service } = await render();
    const acted: number[] = [];
    service.show({ title: 'Job queued', action: 'View job', onAction: () => acted.push(1) });
    service.show({ tone: 'danger', title: 'Job failed' });
    await fixture.whenStable();
    el.querySelector<HTMLButtonElement>('.toast__action')!.click();
    await fixture.whenStable();
    expect(acted).toEqual([1]);
    expect(el.querySelectorAll('.toast')).toHaveLength(1);
    el.querySelector<HTMLButtonElement>('.toast__close')!.click();
    await fixture.whenStable();
    expect(el.querySelectorAll('.toast')).toHaveLength(0);
  });

  it('pauses a toast on hover and focus', async () => {
    const { el, fixture, service } = await render();
    const ref = service.show({ title: 'Job started' });
    const pause = vi.spyOn(service, 'pause');
    const resume = vi.spyOn(service, 'resume');
    await fixture.whenStable();
    const toast = el.querySelector('.toast')!;
    toast.dispatchEvent(new MouseEvent('mouseenter'));
    toast.dispatchEvent(new MouseEvent('mouseleave'));
    toast.dispatchEvent(new FocusEvent('focusin', { bubbles: true }));
    toast.dispatchEvent(new FocusEvent('focusout', { bubbles: true }));
    expect(pause).toHaveBeenCalledTimes(2);
    expect(resume).toHaveBeenCalledTimes(2);
    expect(pause).toHaveBeenCalledWith(ref.id, 'pointer');
    expect(pause).toHaveBeenCalledWith(ref.id, 'focus');
    service.clear();
  });
});
