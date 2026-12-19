// Traces to: L2-035 (welcome page: create a factory or join one)
import { TestBed } from '@angular/core/testing';
import { ChoiceCards, type ChoiceCard } from './choice-cards';

const CHOICES: ChoiceCard[] = [
  {
    id: 'create',
    icon: 'plus',
    title: 'Create a factory',
    text: 'Start a new factory on this computer and invite the others with a join code.',
    action: 'Create a factory',
    primary: true,
  },
  {
    id: 'join',
    icon: 'key-round',
    title: 'Join a factory',
    text: 'Already have a factory? Paste the join code from any computer in it.',
    action: 'Join with a code',
  },
];

async function render() {
  const fixture = TestBed.createComponent(ChoiceCards);
  fixture.componentRef.setInput('choices', CHOICES);
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('ChoiceCards', () => {
  it('draws each choice as a section labelled by its h2', async () => {
    const { el } = await render();
    expect(el.classList).toContain('choice-cards');
    const cards = el.querySelectorAll('section.choice-cards__card');
    expect(cards).toHaveLength(2);
    const title = cards[1].querySelector('h2.choice-cards__title') as HTMLElement;
    expect(title.textContent?.trim()).toBe('Join a factory');
    expect(cards[1].getAttribute('aria-labelledby')).toBe(title.id);
    expect(cards[1].querySelector('.choice-cards__text')?.textContent).toContain('Paste the join code');
    expect(cards[1].querySelector('.choice-cards__icon tutti-icon')?.getAttribute('aria-hidden')).toBe(
      'true',
    );
  });

  it('gives the primary choice a primary button and the other a secondary one', async () => {
    const { el } = await render();
    const actions = el.querySelectorAll<HTMLButtonElement>('button.choice-cards__action');
    expect(actions[0].classList).toContain('button--primary');
    expect(actions[1].classList).toContain('button--secondary');
    expect(actions[1].textContent?.trim()).toBe('Join with a code');
  });

  it('emits choose with the id', async () => {
    const { fixture, el } = await render();
    const seen: string[] = [];
    fixture.componentInstance.choose.subscribe((id) => seen.push(id));
    el.querySelectorAll<HTMLButtonElement>('button.choice-cards__action')[1].click();
    expect(seen).toEqual(['join']);
  });
});
