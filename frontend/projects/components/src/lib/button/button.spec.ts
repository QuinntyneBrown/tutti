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
  readonly block = signal(false);
  readonly collapse = signal(false);
  clicks = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const button = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
  const link = fixture.nativeElement.querySelector('a.as-link') as HTMLAnchorElement;
  return { fixture, host: fixture.componentInstance, button, link };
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

  it.each(['danger', 'danger-quiet', 'ghost', 'link', 'pill'] as const)(
    'takes the %s variant from the design system',
    async (variant) => {
      const { fixture, host, button } = await render();
      host.variant.set(variant);
      await fixture.whenStable();
      expect(button.classList).toContain(`button--${variant}`);
    },
  );

  it('comes in sm, md and lg, and can fill its container', async () => {
    const { fixture, host, button } = await render();
    host.size.set('lg');
    host.block.set(true);
    await fixture.whenStable();
    expect(button.classList).toContain('button--lg');
    expect(button.classList).toContain('button--block');
  });

  it('wraps its label so it can collapse to the icon on phones, still named', async () => {
    const { fixture, host, button } = await render();
    const label = button.querySelector('.button__label') as HTMLElement;
    expect(label.textContent?.trim()).toBe('Queue job');
    expect(button.classList).not.toContain('button--collapse');
    host.collapse.set(true);
    await fixture.whenStable();
    expect(button.classList).toContain('button--collapse');
  });

  it('styles a link as a button without button-only attributes', async () => {
    const { fixture, host, link } = await render();
    expect(link.classList).toContain('button');
    expect(link.classList).toContain('button--primary');
    expect(link.hasAttribute('type')).toBe(false);
    expect(link.hasAttribute('aria-disabled')).toBe(false);
    host.disabled.set(true);
    await fixture.whenStable();
    expect(link.getAttribute('aria-disabled')).toBe('true');
    expect(link.hasAttribute('disabled')).toBe(false);
  });
});
