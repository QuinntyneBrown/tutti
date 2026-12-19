// Traces to: L2-056
import { TestBed } from '@angular/core/testing';
import { LiveAnnouncer } from './live-announcer';

describe('LiveAnnouncer', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  // L2-056 AC3: batched changes are announced at most once every 2 s.
  it('speaks at once, then at most once every 2 s, batching what came in between', () => {
    const live = TestBed.inject(LiveAnnouncer);
    live.announce('Design CSV invoice export succeeded');
    vi.advanceTimersByTime(0);
    expect(live.message()).toBe('Design CSV invoice export succeeded');

    live.announce('Fix flaky test is running');
    live.announce('Review PR #209 failed');
    vi.advanceTimersByTime(1000);
    expect(live.message()).toBe('Design CSV invoice export succeeded');
    vi.advanceTimersByTime(1000);
    expect(live.message()).toBe('2 jobs changed: Fix flaky test is running; Review PR #209 failed');
  });
});
