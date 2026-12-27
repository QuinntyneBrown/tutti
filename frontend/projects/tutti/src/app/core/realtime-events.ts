import { DestroyRef, DOCUMENT, Injectable, InjectionToken, inject } from '@angular/core';
import { Observable, Subject } from 'rxjs';

/** The part of EventSource the service uses, so tests can drive a fake. */
export interface EventSourceLike {
  onerror: ((e: Event) => void) | null;
  addEventListener(type: string, listener: (e: MessageEvent) => void): void;
  close(): void;
}

export const EVENT_SOURCE = new InjectionToken<(url: string) => EventSourceLike>('EVENT_SOURCE', {
  providedIn: 'root',
  factory: () => (url: string) => new EventSource(url),
});

/** Every top-level scope: emitted once after a reconnect so all stores reload. */
export const ALL_SCOPES: readonly string[] = ['jobs', 'node', 'peers', 'factory', 'client-tokens', 'tablets'];

const URL = '/api/events';
const BATCH_MS = 50;
const FIRST_RETRY_MS = 1000;
const MAX_RETRY_MS = 30_000;

/**
 * L2-034: one EventSource per tab. data-changed bursts are gathered for 50 ms and emitted as
 * one set of scopes; errors reconnect with backoff from 1 s to 30 s, and the browser's
 * `online` event reconnects at once. After a reconnect, every scope is emitted once.
 */
@Injectable({ providedIn: 'root' })
export class RealtimeEvents {
  private readonly create = inject(EVENT_SOURCE);
  private readonly window = inject(DOCUMENT).defaultView;
  private readonly subject = new Subject<ReadonlySet<string>>();
  private source: EventSourceLike | null = null;
  private pending = new Set<string>();
  private batchTimer: ReturnType<typeof setTimeout> | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private attempt = 0;
  private started = false;
  private lostConnection = false;

  readonly changes: Observable<ReadonlySet<string>> = this.subject.asObservable();

  /** Each time the stream ends or can't be opened. */
  readonly lost = new Subject<void>();

  constructor() {
    const online = () => {
      if (this.started && this.retryTimer !== null) this.reconnectNow();
    };
    this.window?.addEventListener('online', online);
    inject(DestroyRef).onDestroy(() => {
      this.window?.removeEventListener('online', online);
      this.stop();
    });
  }

  start(): void {
    if (this.started) return;
    this.started = true;
    this.open();
  }

  private open(): void {
    const source = this.create(URL);
    this.source = source;
    source.addEventListener('ready', () => {
      this.attempt = 0;
      if (this.lostConnection) {
        this.lostConnection = false;
        this.queue(ALL_SCOPES);
      }
    });
    source.addEventListener('data-changed', (e) => {
      try {
        const scopes = (JSON.parse(e.data) as { scopes?: unknown }).scopes;
        if (Array.isArray(scopes)) this.queue(scopes.filter((s): s is string => typeof s === 'string'));
      } catch {
        // Ignore a malformed event; the next one carries the state.
      }
    });
    source.onerror = () => this.retry();
  }

  private queue(scopes: readonly string[]): void {
    scopes.forEach((s) => this.pending.add(s));
    this.batchTimer ??= setTimeout(() => {
      this.batchTimer = null;
      const batch = this.pending;
      this.pending = new Set();
      if (batch.size > 0) this.subject.next(batch);
    }, BATCH_MS);
  }

  private retry(): void {
    this.source?.close();
    this.source = null;
    this.lostConnection = true;
    if (this.retryTimer !== null) clearTimeout(this.retryTimer);
    const delay = Math.min(MAX_RETRY_MS, FIRST_RETRY_MS * 2 ** this.attempt);
    this.attempt++;
    this.lost.next();
    this.retryTimer = setTimeout(() => {
      this.retryTimer = null;
      this.open();
    }, delay);
  }

  private reconnectNow(): void {
    if (this.retryTimer !== null) clearTimeout(this.retryTimer);
    this.retryTimer = null;
    this.open();
  }

  private stop(): void {
    this.source?.close();
    if (this.retryTimer !== null) clearTimeout(this.retryTimer);
    if (this.batchTimer !== null) clearTimeout(this.batchTimer);
  }
}
