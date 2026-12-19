// Traces to: L2-037 AC4 (warning in the New job dialog), design system inline message page (tone icon,
// default-colour lead sentence, muted text; role alert for danger, status otherwise).
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FeedbackTone, InlineMessage } from './inline-message';

@Component({ imports: [InlineMessage], templateUrl: './inline-message.spec.host.html' })
class Host {
  readonly tone = signal<FeedbackTone>('danger');
  readonly lead = signal<string | undefined>("The job wasn't queued.");
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return {
    fixture,
    host: fixture.componentInstance,
    el: fixture.nativeElement.querySelector('tutti-inline-message') as HTMLElement,
  };
}

describe('InlineMessage', () => {
  it('opens with the lead sentence and is an alert for danger', async () => {
    const { el } = await render();
    expect(el.classList).toContain('inline-message');
    expect(el.classList).toContain('inline-message--danger');
    expect(el.getAttribute('role')).toBe('alert');
    expect(el.querySelector('.inline-message__icon')).not.toBeNull();
    const body = el.querySelector('.inline-message__body')!;
    expect(body.querySelector('.inline-message__lead')!.textContent).toContain("The job wasn't queued.");
    expect(body.textContent).toContain("couldn't save it");
  });

  it('is a status for the other tones, and the lead is optional', async () => {
    const { el, host, fixture } = await render();
    for (const tone of ['info', 'success', 'warning'] as const) {
      host.tone.set(tone);
      await fixture.whenStable();
      expect(el.classList).toContain(`inline-message--${tone}`);
      expect(el.getAttribute('role')).toBe('status');
    }
    host.lead.set(undefined);
    await fixture.whenStable();
    expect(el.querySelector('.inline-message__lead')).toBeNull();
  });
});
