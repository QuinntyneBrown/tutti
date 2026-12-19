// Traces to: design system "Card" (bordered surface; interactive, selected, flush; well)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Card } from './card';

@Component({
  imports: [Card],
  templateUrl: './card.spec.host.html',
})
class Host {
  readonly heading = signal<string | null>('Studio');
  readonly interactive = signal(false);
  readonly selected = signal(false);
  readonly flush = signal(false);
  readonly well = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const card = fixture.nativeElement.querySelector('section') as HTMLElement;
  return { fixture, host: fixture.componentInstance, card };
}

describe('Card', () => {
  it('is the .card block on its host element with a heading that names it', async () => {
    const { card } = await render();
    expect(card.classList).toContain('card');
    const title = card.querySelector('.card__header h3.card__title') as HTMLElement;
    expect(title.textContent?.trim()).toBe('Studio');
    expect(card.getAttribute('aria-labelledby')).toBe(title.id);
    expect(card.querySelector('.card__header #aside')).not.toBeNull();
  });

  it('puts the body after the header and the footer in .card__footer', async () => {
    const { card } = await render();
    expect(card.querySelector('.card__header')!.nextElementSibling!.id).toBe('body');
    expect(card.querySelector('.card__footer #actions')).not.toBeNull();
  });

  it('adds modifiers for interactive, selected and flush', async () => {
    const { fixture, host, card } = await render();
    host.interactive.set(true);
    host.selected.set(true);
    host.flush.set(true);
    await fixture.whenStable();
    expect(card.classList).toContain('card--interactive');
    expect(card.classList).toContain('card--selected');
    expect(card.classList).toContain('card--flush');
  });

  it('becomes a .well instead of a card', async () => {
    const { fixture, host, card } = await render();
    host.well.set(true);
    await fixture.whenStable();
    expect(card.classList).toContain('well');
    expect(card.classList).not.toContain('card');
  });

  it('leaves out the header without a heading', async () => {
    const { fixture, host, card } = await render();
    host.heading.set(null);
    await fixture.whenStable();
    expect(card.querySelector('.card__header')).toBeNull();
    expect(card.hasAttribute('aria-labelledby')).toBe(false);
  });

  it('hides the footer when nothing is projected into it', async () => {
    const fixture = TestBed.createComponent(Card);
    await fixture.whenStable();
    const footer = (fixture.nativeElement as HTMLElement).querySelector('.card__footer')!;
    expect(footer.matches(':empty')).toBe(true);
  });
});
