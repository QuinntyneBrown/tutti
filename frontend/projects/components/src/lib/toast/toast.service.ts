import { Injectable, signal } from '@angular/core';
import type { ToastTone } from './toast';

/** How long a toast of any tone stays before it dismisses itself (L2-265). */
export const TOAST_DURATION_MS = 5000;

/** What can hold a toast on screen. */
export type ToastHold = 'pointer' | 'focus';

export interface ToastOptions {
  readonly tone?: ToastTone;
  /** The event: "Job queued", "Job failed". */
  readonly title: string;
  /** Names the job and the computer. */
  readonly text?: string;
  /** The action label: "View job", "View output". */
  readonly action?: string;
  readonly onAction?: () => void;
  /** Milliseconds before it dismisses itself, TOAST_DURATION_MS by default; null keeps it. */
  readonly duration?: number | null;
  /**
   * False when the page announces the event itself, e.g. through a batched live region
   * (L2-056 AC3): the toast is then `aria-live="off"` inside the polite region. Default true.
   */
  readonly announce?: boolean;
}

export interface ActiveToast {
  readonly id: number;
  readonly tone: ToastTone;
  readonly title: string;
  readonly text?: string;
  readonly action?: string;
  readonly announce: boolean;
}

export interface ToastRef {
  readonly id: number;
  dismiss(): void;
}

interface Timer {
  handle: ReturnType<typeof setTimeout> | null;
  remaining: number;
  startedAt: number;
  readonly holds: Set<ToastHold>;
}

/**
 * Shows toasts in the `tutti-toast-region`. Every tone, failures included, dismisses after 5 s and
 * pauses while hovered or focused (L2-265, design system notifications).
 */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly items = signal<readonly ActiveToast[]>([]);
  private readonly actions = new Map<number, () => void>();
  private readonly timers = new Map<number, Timer>();
  private nextId = 0;

  /** The toasts on screen, oldest first. */
  readonly toasts = this.items.asReadonly();

  show(options: ToastOptions): ToastRef {
    const id = ++this.nextId;
    const tone = options.tone ?? 'info';
    this.items.update((list) => [
      ...list,
      { id, tone, title: options.title, text: options.text, action: options.action, announce: options.announce ?? true },
    ]);
    if (options.onAction) this.actions.set(id, options.onAction);
    const duration = options.duration !== undefined ? options.duration : TOAST_DURATION_MS;
    if (duration !== null) {
      this.timers.set(id, { handle: null, remaining: duration, startedAt: 0, holds: new Set() });
      this.start(id);
    }
    return { id, dismiss: () => this.dismiss(id) };
  }

  dismiss(id: number): void {
    const timer = this.timers.get(id);
    if (timer?.handle) clearTimeout(timer.handle);
    this.timers.delete(id);
    this.actions.delete(id);
    this.items.update((list) => list.filter((t) => t.id !== id));
  }

  /** Runs the toast's action, then dismisses it. */
  act(id: number): void {
    const action = this.actions.get(id);
    this.dismiss(id);
    action?.();
  }

  /** Stops the dismiss timer while the pointer is over the toast or focus is inside it. */
  pause(id: number, hold: ToastHold = 'pointer'): void {
    const timer = this.timers.get(id);
    if (!timer) return;
    timer.holds.add(hold);
    if (!timer.handle) return;
    clearTimeout(timer.handle);
    timer.handle = null;
    timer.remaining -= Date.now() - timer.startedAt;
  }

  /** Releases one hold; once nothing holds the toast, the timer restarts with the time it had left. */
  resume(id: number, hold: ToastHold = 'pointer'): void {
    this.timers.get(id)?.holds.delete(hold);
    this.start(id);
  }

  private start(id: number): void {
    const timer = this.timers.get(id);
    if (!timer || timer.handle || timer.holds.size) return;
    timer.startedAt = Date.now();
    timer.handle = setTimeout(() => this.dismiss(id), Math.max(0, timer.remaining));
  }

  clear(): void {
    for (const id of this.items().map((t) => t.id)) this.dismiss(id);
  }
}
