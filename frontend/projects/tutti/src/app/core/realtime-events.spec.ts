// Traces to: L2-034
import { TestBed } from '@angular/core/testing';
import { EVENT_SOURCE, RealtimeEvents } from './realtime-events';
import { FakeEventSource } from '../testing/fake-event-source';

describe('RealtimeEvents', () => {
  let emissions: ReadonlySet<string>[];

  beforeEach(() => {
    vi.useFakeTimers();
    FakeEventSource.instances = [];
    emissions = [];
    TestBed.configureTestingModule({
      providers: [{ provide: EVENT_SOURCE, useValue: (url: string) => new FakeEventSource(url) }],
    });
    const realtime = TestBed.inject(RealtimeEvents);
    realtime.changes.subscribe((s) => emissions.push(s));
    realtime.start();
  });

  afterEach(() => vi.useRealTimers());

  it('keeps one EventSource per tab', () => {
    TestBed.inject(RealtimeEvents).start();
    expect(FakeEventSource.instances.length).toBe(1);
    expect(FakeEventSource.last.url).toBe('/api/events');
  });

  // L2-034 AC1: a burst becomes one emission with every scope.
  it('gathers a burst of data-changed events into one emission', () => {
    const source = FakeEventSource.last;
    source.emit('ready');
    for (let i = 0; i < 10; i++) {
      source.changed('jobs', `job:${i}`);
      vi.advanceTimersByTime(3);
    }
    expect(emissions.length).toBe(0);
    vi.advanceTimersByTime(50);
    expect(emissions.length).toBe(1);
    expect([...emissions[0]].sort()).toEqual(['jobs', ...Array.from({ length: 10 }, (_, i) => `job:${i}`)].sort());
  });

  it('reconnects with backoff from 1 s up to 30 s', () => {
    const delays: number[] = [];
    for (let attempt = 0; attempt < 7; attempt++) {
      const before = FakeEventSource.instances.length;
      FakeEventSource.last.fail();
      expect(FakeEventSource.instances[before - 1].closed).toBe(true);
      let waited = 0;
      while (FakeEventSource.instances.length === before) {
        vi.advanceTimersByTime(100);
        waited += 100;
      }
      delays.push(waited);
    }
    expect(delays).toEqual([1000, 2000, 4000, 8000, 16000, 30000, 30000]);
  });

  // L2-034 AC2: back online means a new stream within 1 s and one reload of the stores.
  it('reconnects at once when the browser goes back online, then reloads once', () => {
    FakeEventSource.last.emit('ready');
    FakeEventSource.last.fail();
    FakeEventSource.last.fail();
    vi.advanceTimersByTime(500);
    const before = FakeEventSource.instances.length;

    window.dispatchEvent(new Event('online'));
    expect(FakeEventSource.instances.length).toBe(before + 1);

    FakeEventSource.last.emit('ready');
    vi.advanceTimersByTime(50);
    expect(emissions.length).toBe(1);
    expect([...emissions[0]].sort()).toEqual(['client-tokens', 'factory', 'jobs', 'node', 'peers', 'tablets']);

    vi.advanceTimersByTime(60_000);
    expect(FakeEventSource.instances.length).toBe(before + 1);
  });
});
