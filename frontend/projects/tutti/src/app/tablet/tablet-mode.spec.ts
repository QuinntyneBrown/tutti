// Traces to: L2-297 AC2, L2-302 AC1 and AC2, L2-306 AC2, AC3 and AC5
import { TestBed } from '@angular/core/testing';
import { FullScreenService } from '@tutti/components';
import { TabletMode } from '../core/tablet-mode';
import { THIS_DEVICE } from '../core/this-device';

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
    mode.leave();
    expect(mode.on()).toBe(false);
  });

  it('returns to the desktop without discarding the tablet preferences', () => {
    const mode = TestBed.inject(TabletMode);
    const leave = vi.spyOn(TestBed.inject(FullScreenService), 'leave');
    mode.enter();
    mode.change({ textSize: 'larger', side: 'right', keepAwake: false });
    expect(mode.canLeave).toBe(true);
    mode.leave();
    expect(leave).toHaveBeenCalledOnce();
    TestBed.resetTestingModule();
    const again = TestBed.inject(TabletMode);
    expect([again.on(), again.textSize(), again.side(), again.keepAwake()]).toEqual([false, 'larger', 'right', false]);
  });

  it('keeps a paired tablet in tablet mode even if asked to leave', () => {
    TestBed.configureTestingModule({ providers: [{ provide: THIS_DEVICE, useValue: 'paired' }] });
    const mode = TestBed.inject(TabletMode);
    const leave = vi.spyOn(TestBed.inject(FullScreenService), 'leave');
    mode.enter();
    expect(mode.canLeave).toBe(false);
    mode.leave();
    expect(mode.on()).toBe(true);
    expect(leave).not.toHaveBeenCalled();
  });

  it('ignores a stored value that it doesn’t know', () => {
    localStorage.setItem('tutti-tablet', '7');
    expect(TestBed.inject(TabletMode).on()).toBe(false);
  });
});
