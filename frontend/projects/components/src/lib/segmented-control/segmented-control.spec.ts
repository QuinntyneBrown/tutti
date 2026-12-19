// Traces to: L2-037 (kind, priority, attempts in New job), L2-056 AC2, the design system's Segmented control page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SegmentedControl, SegmentedOption } from './segmented-control';

@Component({
  imports: [SegmentedControl],
  templateUrl: './segmented-control.spec.host.html',
})
class Host {
  readonly options = signal<readonly SegmentedOption[]>([1, 2, 3]);
  readonly value = signal<string | number | null>(2);
  readonly mono = signal(false);
  readonly disabled = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const group = root.querySelector('tutti-segmented-control') as HTMLElement;
  const options = () => Array.from(group.querySelectorAll('button')) as HTMLButtonElement[];
  return { fixture, host: fixture.componentInstance, group, options };
}

describe('SegmentedControl', () => {
  it('is a named radiogroup of radio buttons, the segmented block', async () => {
    const { group, options } = await render();
    expect(group.classList).toContain('segmented');
    expect(group.getAttribute('role')).toBe('radiogroup');
    expect(group.getAttribute('aria-label')).toBe('Attempts');
    expect(options().map((o) => o.textContent?.trim())).toEqual(['1', '2', '3']);
    for (const option of options()) {
      expect(option.type).toBe('button');
      expect(option.getAttribute('role')).toBe('radio');
      expect(option.classList).toContain('segmented__option');
    }
    expect(options().map((o) => o.getAttribute('aria-checked'))).toEqual([
      'false',
      'true',
      'false',
    ]);
  });

  it('selects an option on click and binds the value both ways', async () => {
    const { fixture, host, options } = await render();
    options()[2].click();
    await fixture.whenStable();
    expect(host.value()).toBe(3);
    expect(options()[2].getAttribute('aria-checked')).toBe('true');
    host.value.set(1);
    await fixture.whenStable();
    expect(options()[0].getAttribute('aria-checked')).toBe('true');
  });

  it('moves and selects with the arrow keys', async () => {
    const { fixture, host, options } = await render();
    options()[1].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    await fixture.whenStable();
    expect(host.value()).toBe(3);
    expect(document.activeElement).toBe(options()[2]);
    options()[2].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    await fixture.whenStable();
    expect(host.value()).toBe(1);
    options()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
    await fixture.whenStable();
    expect(host.value()).toBe(3);
  });

  it('takes labelled options and a mono variant', async () => {
    const { fixture, host, group, options } = await render();
    host.options.set([
      { value: 'low', label: 'low' },
      { value: 'normal', label: 'normal' },
    ]);
    host.mono.set(true);
    await fixture.whenStable();
    expect(options().map((o) => o.textContent?.trim())).toEqual(['low', 'normal']);
    expect(group.classList).toContain('segmented--mono');
  });

  it('disables every option while saving', async () => {
    const { fixture, host, options } = await render();
    host.disabled.set(true);
    await fixture.whenStable();
    expect(options().every((o) => o.disabled)).toBe(true);
    options()[0].click();
    expect(host.value()).toBe(2);
  });
});
