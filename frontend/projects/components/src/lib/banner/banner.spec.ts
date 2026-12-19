// Traces to: design system banner page (factory-wide news under the header: toned edge and icon, muted
// text, optional Signal action; role alert for warning and danger, status otherwise; persists).
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Banner } from './banner';
import type { FeedbackTone } from '../inline-message/inline-message';

@Component({ imports: [Banner], templateUrl: './banner.spec.host.html' })
class Host {
  readonly tone = signal<FeedbackTone>('info');
  readonly action = signal<string | undefined>(undefined);
  acted = 0;
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return { fixture, host: fixture.componentInstance, el: fixture.nativeElement.querySelector('tutti-banner') as HTMLElement };
}

describe('Banner', () => {
  it('is an info status band with an icon and the text', async () => {
    const { el } = await render();
    expect(el.classList).toContain('banner');
    expect(el.classList).toContain('banner--info');
    expect(el.getAttribute('role')).toBe('status');
    expect(el.querySelector('.banner__icon')).not.toBeNull();
    expect(el.querySelector('.banner__text')!.textContent).toContain('48 s behind');
    expect(el.querySelector('.banner__action')).toBeNull();
    expect(el.querySelector('[aria-label="Dismiss"]')).toBeNull();
  });

  it('is an alert for warning and danger', async () => {
    const { el, host, fixture } = await render();
    host.tone.set('warning');
    await fixture.whenStable();
    expect(el.classList).toContain('banner--warning');
    expect(el.getAttribute('role')).toBe('alert');
    host.tone.set('danger');
    await fixture.whenStable();
    expect(el.getAttribute('role')).toBe('alert');
    host.tone.set('success');
    await fixture.whenStable();
    expect(el.getAttribute('role')).toBe('status');
  });

  it('shows the action and emits acted', async () => {
    const { el, host, fixture } = await render();
    host.action.set('How to fix');
    await fixture.whenStable();
    const action = el.querySelector<HTMLButtonElement>('.banner__action')!;
    expect(action.type).toBe('button');
    expect(action.textContent).toContain('How to fix');
    action.click();
    expect(host.acted).toBe(1);
  });
});
