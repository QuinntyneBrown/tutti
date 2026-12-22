import { Signal, effect, signal } from '@angular/core';

/** Synchronous readings and ticks share one epoch-millisecond timeline. */
export interface TimeSource {
  now(): number;
  subscribe(tick: (ms: number) => void): () => void;
}

export function reading(source: Signal<TimeSource>, active = () => true) {
  const now = signal(0);
  effect((cleanup) => {
    if (!active()) return;
    const clock = source();
    now.set(clock.now());
    cleanup(clock.subscribe((ms) => now.set(ms)));
  });
  return now.asReadonly();
}

export function pad(value: number) {
  return String(value).padStart(2, '0');
}
