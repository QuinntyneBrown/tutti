// Traces to: L2-038 AC4 ("Job not found" page), design system error page (offline and service
// unreachable: icon tint, title as the page h1 that takes focus, text, reference, one recovery action).
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ErrorPage, ErrorPageTone } from './error-page';
import type { IconName } from '../icon/icon';

@Component({ imports: [ErrorPage], templateUrl: './error-page.spec.host.html' })
class Host {
  readonly heading = signal('You’re offline');
  readonly text = signal('Tutti needs the same Wi-Fi network as the other computers in Studio.');
  readonly icon = signal<IconName>('wifi-off');
  readonly tone = signal<ErrorPageTone>('neutral');
  readonly reference = signal<string | undefined>(undefined);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  return { fixture, host: fixture.componentInstance, el: fixture.nativeElement.querySelector('tutti-error-page') as HTMLElement };
}

describe('ErrorPage', () => {
  it('shows the icon tile, h1 title, text and the recovery action', async () => {
    const { el } = await render();
    expect(el.classList).toContain('error-page');
    expect(el.querySelector('.error-page__icon tutti-icon')).not.toBeNull();
    const title = el.querySelector('h1.error-page__title')!;
    expect(title.textContent).toContain('You’re offline');
    expect(el.querySelector('.error-page__text')!.textContent).toContain('same Wi-Fi');
    expect(el.querySelector('.error-page__actions .retry')).not.toBeNull();
    expect(el.querySelector('.error-page__reference')).toBeNull();
  });

  it('moves focus to the title when shown', async () => {
    const { el } = await render();
    const title = el.querySelector<HTMLElement>('.error-page__title')!;
    expect(title.getAttribute('tabindex')).toBe('-1');
    expect(document.activeElement).toBe(title);
  });

  it('has a danger tint and a reference id', async () => {
    const { el, host, fixture } = await render();
    host.tone.set('danger');
    host.reference.set('node-7f3a');
    await fixture.whenStable();
    expect(el.querySelector('.error-page__icon')!.classList).toContain('error-page__icon--danger');
    expect(el.querySelector('.error-page__reference')!.textContent).toContain('Reference: node-7f3a');
  });
});
