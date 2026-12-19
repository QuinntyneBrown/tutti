// Traces to: design system alert page (bordered message with a toned left edge, title, text, actions;
// role alert for danger, status otherwise).
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Alert, AlertActions } from './alert';
import type { FeedbackTone } from '../inline-message/inline-message';

@Component({ imports: [Alert, AlertActions], templateUrl: './alert.spec.host.html' })
class Host {
  readonly tone = signal<FeedbackTone>('info');
  readonly heading = signal<string | undefined>("Couldn't load");
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return { fixture, host: fixture.componentInstance, el: fixture.nativeElement.querySelector('tutti-alert') as HTMLElement };
}

describe('Alert', () => {
  it('is an info status with icon, title, text and actions', async () => {
    const { el } = await render();
    expect(el.classList).toContain('alert');
    expect(el.classList).toContain('alert--info');
    expect(el.getAttribute('role')).toBe('status');
    expect(el.querySelector('.alert__icon')).not.toBeNull();
    expect(el.querySelector('.alert__body .alert__title')!.textContent).toContain("Couldn't load");
    expect(el.querySelector('.alert__body')!.textContent).toContain("isn't answering");
    expect(el.querySelector('.alert__actions .retry')).not.toBeNull();
  });

  it('is an alert for danger, and the title is optional', async () => {
    const { el, host, fixture } = await render();
    host.tone.set('danger');
    host.heading.set(undefined);
    await fixture.whenStable();
    expect(el.classList).toContain('alert--danger');
    expect(el.getAttribute('role')).toBe('alert');
    expect(el.querySelector('.alert__title')).toBeNull();
    host.tone.set('warning');
    await fixture.whenStable();
    expect(el.getAttribute('role')).toBe('status');
  });
});
