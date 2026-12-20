// Traces to: L2-036 AC2 / L2-037 AC1 (toasts "Job queued", "Joined <factory>"), design system toast page
// (tone icon, title, body, Signal action, × labelled Dismiss, Esc dismisses when focused).
import { TestBed } from '@angular/core/testing';
import { Toast, ToastTone } from './toast';

async function render(inputs: { tone?: ToastTone; heading: string; text?: string; action?: string; announce?: boolean }) {
  const fixture = TestBed.createComponent(Toast);
  for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
  const events: string[] = [];
  fixture.componentInstance.acted.subscribe(() => events.push('acted'));
  fixture.componentInstance.dismissed.subscribe(() => events.push('dismissed'));
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement, events };
}

describe('Toast', () => {
  it('is an info toast by default with a title and no body or action', async () => {
    const { el } = await render({ heading: 'Job started' });
    expect(el.classList).toContain('toast');
    expect(el.classList).toContain('toast--info');
    expect(el.querySelector('.toast__icon')).not.toBeNull();
    expect(el.querySelector('.toast__title')!.textContent).toContain('Job started');
    expect(el.querySelector('.toast__text')).toBeNull();
    expect(el.querySelector('.toast__action')).toBeNull();
  });

  it('shows the tone, body and action, and emits acted', async () => {
    const { el, fixture, events } = await render({
      tone: 'danger',
      heading: 'Job failed',
      text: "Review PR #209 exited with code 1 on Kofi's ThinkPad.",
      action: 'View output',
    });
    expect(el.classList).toContain('toast--danger');
    expect(el.querySelector('.toast__text')!.textContent).toContain('exited with code 1');
    const action = el.querySelector<HTMLButtonElement>('.toast__action')!;
    expect(action.textContent).toContain('View output');
    action.click();
    expect(events).toEqual(['acted']);
    fixture.componentRef.setInput('tone', 'success');
    await fixture.whenStable();
    expect(el.classList).toContain('toast--success');
    expect(el.classList).not.toContain('toast--danger');
  });

  it('dismisses from × (labelled Dismiss) and from Escape', async () => {
    const { el, events } = await render({ heading: 'Job cancelled' });
    const close = el.querySelector<HTMLButtonElement>('.toast__close')!;
    expect(close.getAttribute('aria-label')).toBe('Dismiss');
    close.click();
    close.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(events).toEqual(['dismissed', 'dismissed']);
  });

  // L2-056 AC3: a toast the page announces in its batched live region is not read out again.
  it('is silent in the polite region when announce is false', async () => {
    const loud = await render({ heading: 'Job queued' });
    expect(loud.el.hasAttribute('aria-live')).toBe(false);
    const quiet = await render({ heading: 'Job started', announce: false });
    expect(quiet.el.getAttribute('aria-live')).toBe('off');
  });
});
