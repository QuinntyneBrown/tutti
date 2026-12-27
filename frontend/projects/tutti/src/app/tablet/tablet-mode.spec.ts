// Traces to: L2-297 AC2, L2-302 AC1 and AC2
import { TestBed } from '@angular/core/testing';
import { TabletMode } from '../core/tablet-mode';

const root = document.documentElement;

describe('TabletMode', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => {
    delete root.dataset['density'];
    delete root.dataset['textSize'];
    localStorage.clear();
    vi.restoreAllMocks();
  });

  it('keeps its choices on this device and its sizes on its own pages', () => {
    const mode = TestBed.inject(TabletMode);
    mode.enter();
    mode.change({ textSize: 'largest', side: 'right' });
    TestBed.tick();
    expect(root.dataset).toMatchObject({ density: 'tablet', textSize: 'largest' });
    mode.active.set(false);
    TestBed.tick();
    expect(root.dataset['density']).toBeUndefined();

    TestBed.resetTestingModule();
    const again = TestBed.inject(TabletMode);
    expect([again.on(), again.textSize(), again.side(), again.keepAwake()]).toEqual([true, 'largest', 'right', true]);
  });

  it('works when nothing can be stored', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    const mode = TestBed.inject(TabletMode);
    mode.enter();
    TestBed.tick();
    expect(root.dataset['density']).toBe('tablet');
  });

  it('ignores a stored value that it doesn’t know', () => {
    localStorage.setItem('tutti-tablet', '7');
    expect(TestBed.inject(TabletMode).on()).toBe(false);
  });
});
