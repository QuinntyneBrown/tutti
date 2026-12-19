// Traces to: L2-036
import { TestBed } from '@angular/core/testing';
import { Clock } from './clock';

describe('Clock', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  // L2-036 AC1: running timers update every second.
  it('ticks every second', () => {
    vi.setSystemTime(new Date(2026, 11, 19, 14, 0, 0));
    const clock = TestBed.inject(Clock);
    const start = clock.now();
    vi.advanceTimersByTime(1000);
    expect(clock.now() - start).toBe(1000);
    vi.advanceTimersByTime(3000);
    expect(clock.now() - start).toBe(4000);
  });
});
