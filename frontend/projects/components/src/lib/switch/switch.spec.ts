// Traces to: L2-040 (Accept jobs switch), L2-049 (consent before turning on), the design system's Switch page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormField as SignalFormField, form } from '@angular/forms/signals';
import { Switch } from './switch';

@Component({
  imports: [Switch, SignalFormField],
  templateUrl: './switch.spec.host.html',
})
class Host {
  readonly push = signal(false);
  readonly disabled = signal(false);
  readonly manual = signal(false);
  readonly requests: boolean[] = [];
  readonly model = signal({ accept: true });
  readonly settings = form(this.model);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const [control, bound] = Array.from(root.querySelectorAll('button')) as HTMLButtonElement[];
  return { fixture, host: fixture.componentInstance, root, control, bound };
}

describe('Switch', () => {
  it('is a button with role switch, aria-checked and the visible text as its name', async () => {
    const { root, control } = await render();
    expect(root.querySelector('tutti-switch label')?.classList).toContain('switch');
    expect(control.classList).toContain('switch__control');
    expect(control.type).toBe('button');
    expect(control.getAttribute('role')).toBe('switch');
    expect(control.getAttribute('aria-checked')).toBe('false');
    expect(control.getAttribute('aria-label')).toBe('Push commits to a tutti/ branch');
    expect(root.querySelector('.switch__label')?.textContent?.trim()).toBe(
      'Push commits to a tutti/ branch',
    );
  });

  it('toggles on click (Enter and Space click a button) and binds checked both ways', async () => {
    const { fixture, host, control } = await render();
    control.click();
    await fixture.whenStable();
    expect(host.push()).toBe(true);
    expect(control.getAttribute('aria-checked')).toBe('true');
    host.push.set(false);
    await fixture.whenStable();
    expect(control.getAttribute('aria-checked')).toBe('false');
  });

  it('in manual mode asks for the change instead of making it', async () => {
    const { fixture, host, control } = await render();
    host.manual.set(true);
    await fixture.whenStable();
    control.click();
    await fixture.whenStable();
    expect(host.requests).toEqual([true]);
    expect(host.push()).toBe(false);
    expect(control.getAttribute('aria-checked')).toBe('false');
  });

  it('honours disabled', async () => {
    const { fixture, host, control } = await render();
    host.disabled.set(true);
    await fixture.whenStable();
    expect(control.disabled).toBe(true);
  });

  it('works with Angular signal forms', async () => {
    const { fixture, host, bound } = await render();
    expect(bound.getAttribute('aria-checked')).toBe('true');
    bound.click();
    await fixture.whenStable();
    expect(host.model().accept).toBe(false);
  });
});

describe('Switch with the label before', () => {
  // MP New job dialog: "Push commits to a tutti/ branch", then the switch at the row's end.
  it('puts the visible text first and the switch at the end of the row', async () => {
    const fixture = TestBed.createComponent(Switch);
    fixture.componentRef.setInput('label', 'Push commits');
    fixture.componentRef.setInput('labelBefore', true);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.classList).toContain('switch--label-before');
    const label = root.querySelector('label.switch')!;
    expect(Array.from(label.children).map((c) => c.className.split(' ')[0])).toEqual(['switch__label', 'switch__control']);
  });
});
