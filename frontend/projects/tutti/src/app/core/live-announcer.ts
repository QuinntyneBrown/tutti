import { DestroyRef, Injectable, inject, signal } from '@angular/core';

/** The shortest gap between two announcements (L2-056 AC3). */
export const ANNOUNCE_GAP_MS = 2000;

/**
 * The page's polite live region text (L2-056 AC3). The first message is spoken at once; what
 * arrives within the next 2 s is gathered and spoken as one batch, so a burst of job changes
 * never floods a screen reader.
 */
@Injectable({ providedIn: 'root' })
export class LiveAnnouncer {
  readonly message = signal('');
  private queue: string[] = [];
  private timer: ReturnType<typeof setTimeout> | null = null;
  private lastSpoken = -Infinity;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      if (this.timer !== null) clearTimeout(this.timer);
    });
  }

  announce(text: string): void {
    this.queue.push(text);
    if (this.timer !== null) return;
    const wait = Math.max(0, this.lastSpoken + ANNOUNCE_GAP_MS - Date.now());
    this.timer = setTimeout(() => this.flush(), wait);
  }

  /** Speaks what is queued now. */
  flush(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
    const queued = this.queue;
    this.queue = [];
    if (queued.length === 0) return;
    this.lastSpoken = Date.now();
    this.message.set(queued.length === 1 ? queued[0] : `${queued.length} jobs changed: ${queued.join('; ')}`);
  }
}
