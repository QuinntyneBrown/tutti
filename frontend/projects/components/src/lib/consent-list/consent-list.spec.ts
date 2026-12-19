// Traces to: L2-049 (what accepting jobs means), the design system's Consent list page
import { TestBed } from '@angular/core/testing';
import { ConsentItem, ConsentList } from './consent-list';

const ITEMS: readonly ConsentItem[] = [
  { icon: 'user-round', text: 'Agents start in your user account.' },
  { icon: 'folder-lock', text: 'They can read and change files in their own job folder.' },
  { icon: 'key-round', text: 'Your keys and tokens never leave this computer.' },
];

describe('ConsentList', () => {
  it('is a plain list: a decorative icon tile and a sentence per item', async () => {
    const fixture = TestBed.createComponent(ConsentList);
    fixture.componentRef.setInput('items', ITEMS);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const list = root.querySelector('ul') as HTMLUListElement;
    expect(list.classList).toContain('consent-list');
    const items = Array.from(list.querySelectorAll('li.consent-list__item'));
    expect(items.map((i) => i.querySelector('.consent-list__text')?.textContent?.trim())).toEqual(
      ITEMS.map((i) => i.text),
    );
    for (const item of items) {
      const tile = item.querySelector('.consent-list__icon') as HTMLElement;
      expect(tile.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
    }
  });
});
