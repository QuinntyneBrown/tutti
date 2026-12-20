// Traces to: L2-036, L2-074 AC6 (how long until the next callback try)
import { TestBed } from '@angular/core/testing';
import { Clock, waitFor } from './clock';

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

// L2-074 AC6: "Attempt 3 of 5 in <time>".
describe('waitFor', () => {
  it('reads seconds under a minute, then minutes rounded up, and nothing once due', () => {
    expect(waitFor(40_000)).toBe('40 s');
    expect(waitFor(400)).toBe('1 s');
    expect(waitFor(60_000)).toBe('1 min');
    expect(waitFor(150_000)).toBe('3 min');
    expect(waitFor(0)).toBeNull();
    expect(waitFor(-5_000)).toBeNull();
  });
});
