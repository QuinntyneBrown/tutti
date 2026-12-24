// Traces to: L2-268 AC1, AC3, AC6, AC7
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { FactoryLayout } from './layout';

@Component({
  imports: [FactoryLayout],
  templateUrl: './layout.resize.spec.host.html',
})
class Host {
  width: number | null = null;
  height: number | null = null;
}

/** A layout whose window, host width and side column height the test sets. */
async function render(wide = true, stored: Partial<Host> = {}) {
  let observed: Element[] = [];
  let report!: (entries: object[]) => void;
  let media!: () => void;
  const query = { matches: wide, addEventListener: (_: string, f: () => void) => (media = f), removeEventListener() {} };
  vi.stubGlobal('matchMedia', () => query);
  vi.stubGlobal(
    'ResizeObserver',
    class {
      constructor(callback: (entries: object[]) => void) {
        report = callback;
      }
      observe(el: Element) {
        observed.push(el);
      }
      disconnect() {}
    },
  );
  const fixture = TestBed.createComponent(Host);
  Object.assign(fixture.componentInstance, stored);
  await fixture.whenStable();
  const main = (fixture.nativeElement as HTMLElement).querySelector('main')!;
  const side = main.querySelector<HTMLElement>('.factory-layout__side')!;
  const size = async (width: number, height: number) => {
    report(observed.map((target) => ({ target, contentRect: target === main ? { width, height } : { width: 1, height } })));
    await fixture.whenStable();
  };
  const splitters = () => Array.from(main.querySelectorAll<HTMLElement>('tutti-splitter'));
  const press = async (index: number, key: string) => {
    splitters()[index].dispatchEvent(new KeyboardEvent('keydown', { key }));
    await fixture.whenStable();
  };
  const widen = async (matches: boolean) => {
    query.matches = matches;
    media();
    await fixture.whenStable();
  };
  const values = (index: number) =>
    ['aria-valuemin', 'aria-valuenow', 'aria-valuemax'].map((a) => Number(splitters()[index].getAttribute(a)));
  return { fixture, host: fixture.componentInstance, main, side, size, splitters, press, widen, values };
}

describe('FactoryLayout resizing', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('puts a divider between the columns and one between Jobs and Activity, leaving the default sizes to CSS', async () => {
    const l = await render();
    await l.size(1201, 801);
    expect(Array.from(l.main.children, (c) => c.tagName)).toEqual(['SECTION', 'TUTTI-SPLITTER', 'DIV']);
    expect(Array.from(l.side.children, (c) => c.id || c.tagName)).toEqual(['jobs', 'TUTTI-SPLITTER', 'activity']);
    expect(l.splitters().map((s) => s.getAttribute('aria-orientation'))).toEqual(['vertical', 'horizontal']);
    expect(l.main.classList).toContain('factory-layout--resizable');
    expect(l.main.style.gridTemplateColumns).toBe('');
    expect(l.side.style.gridTemplateRows).toBe('');
    expect(l.values(0)).toEqual([360, 500, 640]);
    expect(l.values(1)).toEqual([280, 576, 704]);
  });

  it('resizes both columns and both rows, within the minimum sizes', async () => {
    const l = await render();
    await l.size(1201, 801);
    await l.press(0, 'ArrowLeft');
    expect(l.host.width).toBe(492);
    expect(l.main.style.gridTemplateColumns).toBe('492px 1px minmax(0px, 1fr)');
    await l.press(0, 'End');
    expect(l.host.width).toBe(640);
    await l.press(1, 'ArrowUp');
    expect(l.host.height).toBe(232);
    expect(l.side.style.gridTemplateRows).toBe('minmax(0px, 1fr) 1px 232px');
    await l.press(1, 'Home');
    expect(l.host.height).toBe(520);
    await l.press(1, 'End');
    expect(l.host.height).toBe(96);
  });

  it('clamps remembered sizes to a smaller window and gets them back in a larger one', async () => {
    const l = await render(true, { width: 700, height: 500 });
    await l.size(1001, 601);
    expect(l.values(0)[1]).toBe(440);
    expect(l.values(1)[1]).toBe(280);
    expect(l.side.style.gridTemplateRows).toBe('minmax(0px, 1fr) 1px 320px');
    await l.size(1401, 901);
    expect(l.values(0)[1]).toBe(700);
    expect(l.side.style.gridTemplateRows).toBe('minmax(0px, 1fr) 1px 500px');
    expect([l.host.width, l.host.height]).toEqual([700, 500]);
  });

  it('goes back to the default size on double-click', async () => {
    const l = await render(true, { width: 600, height: 300 });
    await l.size(1201, 801);
    for (const splitter of l.splitters()) splitter.dispatchEvent(new MouseEvent('dblclick'));
    await l.fixture.whenStable();
    expect([l.host.width, l.host.height]).toEqual([null, null]);
    expect(l.main.style.gridTemplateColumns).toBe('');
    expect(l.side.style.gridTemplateRows).toBe('');
  });

  it('has no dividers or sizes while the panels stack', async () => {
    const l = await render(false, { width: 600, height: 300 });
    await l.size(700, 2000);
    expect(l.splitters()).toHaveLength(0);
    expect(l.main.classList).not.toContain('factory-layout--resizable');
    expect(l.main.style.gridTemplateColumns).toBe('');
    await l.widen(true);
    await l.size(1201, 801);
    expect(l.splitters()).toHaveLength(2);
    await l.widen(false);
    expect(l.splitters()).toHaveLength(0);
    expect(l.side.style.gridTemplateRows).toBe('');
  });
});
