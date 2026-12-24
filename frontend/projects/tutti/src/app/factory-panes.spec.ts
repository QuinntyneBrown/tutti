// Traces to: L2-268 AC5, AC6 (the sizes are remembered in this browser)
import { TestBed } from '@angular/core/testing';
import { FACTORY_PANES_KEY, FactoryPanes } from './core/factory-panes';

function panes(stored?: string) {
  if (stored === undefined) localStorage.removeItem(FACTORY_PANES_KEY);
  else localStorage.setItem(FACTORY_PANES_KEY, stored);
  return TestBed.inject(FactoryPanes);
}

describe('Factory panes', () => {
  afterEach(() => localStorage.clear());

  it('has the default sizes with nothing stored', () => {
    const p = panes();
    expect([p.primaryWidth(), p.bottomHeight()]).toEqual([null, null]);
    expect(localStorage.getItem(FACTORY_PANES_KEY)).toBeNull();
  });

  it('reads the stored sizes', () => {
    const p = panes('{"primaryWidth":480,"bottomHeight":300}');
    expect([p.primaryWidth(), p.bottomHeight()]).toEqual([480, 300]);
  });

  for (const stored of ['nonsense', 'null', '7', '{"primaryWidth":"480","bottomHeight":-3}', '{"primaryWidth":1e999,"bottomHeight":0}'])
    it(`falls back to the default layout for ${stored}`, () => {
      const p = panes(stored);
      expect([p.primaryWidth(), p.bottomHeight()]).toEqual([null, null]);
    });

  it('remembers a new size and forgets a restored one', () => {
    const p = panes();
    p.setPrimaryWidth(500);
    p.setBottomHeight(280);
    expect(JSON.parse(localStorage.getItem(FACTORY_PANES_KEY)!)).toEqual({ primaryWidth: 500, bottomHeight: 280 });
    p.setPrimaryWidth(null);
    p.setBottomHeight(null);
    expect(localStorage.getItem(FACTORY_PANES_KEY)).toBeNull();
  });
});
