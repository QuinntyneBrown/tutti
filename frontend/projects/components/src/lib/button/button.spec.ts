// Traces to: L2-037 AC1 (submitting shows a busy state), L2-056 AC2 (keyboard use)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Button, ButtonSize, ButtonVariant } from './button';

@Component({
  imports: [Button],
  templateUrl: './button.spec.host.html',
})
class Host {
  readonly variant = signal<ButtonVariant>('secondary');
  readonly size = signal<ButtonSize>('md');
  readonly busy = signal(false);
  readonly disabled = signal(false);
  clicks = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const button = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
  return { fixture, host: fixture.componentInstance, button };
}

describe('Button', () => {
  it('is a native button of type "button" with the BEM block and its variant and size', async () => {
    const { fixture, host, button } = await render();
    expect(button.type).toBe('button');
    expect(button.classList).toContain('button');
    expect(button.classList).toContain('button--secondary');
    expect(button.classList).toContain('button--md');

    host.variant.set('primary');
    host.size.set('sm');
    await fixture.whenStable();
    expect(button.classList).toContain('button--primary');
    expect(button.classList).not.toContain('button--secondary');
    expect(button.classList).toContain('button--sm');
  });

  it('when busy, sets aria-busy, disables itself and shows a spinner', async () => {
    const { fixture, host, button } = await render();
    expect(button.hasAttribute('aria-busy')).toBe(false);
    expect(button.disabled).toBe(false);
    expect(button.querySelector('.button__spinner')).toBeNull();

    host.busy.set(true);
    await fixture.whenStable();
    expect(button.getAttribute('aria-busy')).toBe('true');
    expect(button.disabled).toBe(true);
    expect(button.querySelector('.button__spinner')).not.toBeNull();
    expect(button.textContent).toContain('Queue job');

    button.click();
    expect(host.clicks).toBe(0);
  });

  it('honours disabled', async () => {
    const { fixture, host, button } = await render();
    host.disabled.set(true);
    await fixture.whenStable();
    expect(button.disabled).toBe(true);
  });
});
