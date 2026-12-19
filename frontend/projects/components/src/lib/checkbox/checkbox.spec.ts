// Traces to: L2-037 (new job options), L2-049 (consent checkbox), the design system's Checkbox page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Checkbox } from './checkbox';

@Component({
  imports: [Checkbox],
  templateUrl: './checkbox.spec.host.html',
})
class Host {
  readonly checked = signal(false);
  readonly indeterminate = signal(false);
  readonly disabled = signal(false);
  readonly invalid = signal(false);
  readonly description = signal('');
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const label = root.querySelector('label') as HTMLLabelElement;
  const box = root.querySelector('input') as HTMLInputElement;
  return { fixture, host: fixture.componentInstance, label, box };
}

describe('Checkbox', () => {
  it('is a native checkbox inside its label, the choice block', async () => {
    const { label, box } = await render();
    expect(label.classList).toContain('choice');
    expect(box.type).toBe('checkbox');
    expect(box.name).toBe('open-pr');
    expect(label.contains(box)).toBe(true);
    expect(label.querySelector('.choice__text')?.textContent?.trim()).toBe(
      'Open a pull request when done',
    );
  });

  it('toggles from its label and binds checked both ways', async () => {
    const { fixture, host, label, box } = await render();
    (label.querySelector('.choice__text') as HTMLElement).click();
    await fixture.whenStable();
    expect(host.checked()).toBe(true);
    expect(box.checked).toBe(true);
    host.checked.set(false);
    await fixture.whenStable();
    expect(box.checked).toBe(false);
  });

  it('puts an optional description inside the label', async () => {
    const { fixture, host, label } = await render();
    expect(label.querySelector('.choice__help')).toBeNull();
    host.description.set('The agent pushes a branch.');
    await fixture.whenStable();
    expect(label.querySelector('.choice__text .choice__help')?.textContent).toBe(
      'The agent pushes a branch.',
    );
  });

  it('can be indeterminate, invalid and disabled', async () => {
    const { fixture, host, box } = await render();
    host.indeterminate.set(true);
    host.invalid.set(true);
    host.disabled.set(true);
    await fixture.whenStable();
    expect(box.indeterminate).toBe(true);
    expect(box.getAttribute('aria-invalid')).toBe('true');
    expect(box.disabled).toBe(true);
  });
});
