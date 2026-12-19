// Traces to: L2-035 AC3–AC4 (factories on this network by name and online count, never a join code)
import { TestBed } from '@angular/core/testing';
import { NearbyFactories, type NearbyFactory } from './nearby-factories';

async function render(factories: NearbyFactory[]) {
  const fixture = TestBed.createComponent(NearbyFactories);
  fixture.componentRef.setInput('factories', factories);
  fixture.componentRef.setInput('listen', 'listening on 239.42.0.7:5310 · Harbour Labs 5G');
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('NearbyFactories', () => {
  it('is a section labelled "Factories on this network"', async () => {
    const { el } = await render([]);
    const section = el.querySelector('section.nearby') as HTMLElement;
    const title = section.querySelector('h2.nearby__title') as HTMLElement;
    expect(title.textContent?.trim()).toBe('Factories on this network');
    expect(section.getAttribute('aria-labelledby')).toBe(title.id);
    expect(title.querySelector('tutti-icon')?.getAttribute('aria-hidden')).toBe('true');
  });

  it('lists each factory by name and online count with a named Join', async () => {
    const { el } = await render([
      { id: 'f1', name: 'Studio', online: 4 },
      { id: 'f2', name: 'Garage', online: 1 },
    ]);
    const items = el.querySelectorAll('ul.nearby__list > li.nearby__item');
    expect(items).toHaveLength(2);
    expect(items[0].querySelector('.nearby__name')?.textContent?.trim()).toBe('Studio');
    expect(items[0].querySelector('.nearby__meta')?.textContent?.trim()).toBe(
      '4 computers online · ask anyone in it for the join code',
    );
    expect(items[1].querySelector('.nearby__meta')?.textContent?.trim()).toBe(
      '1 computer online · ask anyone in it for the join code',
    );
    expect(items[0].querySelector('.status-dot--ok')?.getAttribute('aria-hidden')).toBe('true');
    const join = items[0].querySelector('.nearby__join') as HTMLButtonElement;
    expect(join.tagName).toBe('BUTTON');
    expect(join.getAttribute('aria-label')).toBe('Join Studio');
  });

  it('emits join with the factory', async () => {
    const { fixture, el } = await render([{ id: 'f1', name: 'Studio', online: 4 }]);
    const seen: string[] = [];
    fixture.componentInstance.join.subscribe((f) => seen.push(f.id));
    (el.querySelector('.nearby__join') as HTMLButtonElement).click();
    expect(seen).toEqual(['f1']);
  });

  it('says so when no factory is found, and always shows what it listens on', async () => {
    const { el } = await render([]);
    expect(el.querySelector('ul.nearby__list > li.nearby__empty')?.textContent?.trim()).toBe(
      'No factories found on this network yet. Create one, or ask someone in a factory for its join code.',
    );
    expect(el.querySelector('.nearby__listen')?.textContent?.trim()).toBe(
      'listening on 239.42.0.7:5310 · Harbour Labs 5G',
    );
  });
});
