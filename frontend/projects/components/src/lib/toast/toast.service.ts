import { Injectable, signal } from '@angular/core';
import type { ToastTone } from './toast';

/** How long success, info and warning toasts stay before they dismiss themselves. */
export const TOAST_DURATION_MS = 6000;

export interface ToastOptions {
  readonly tone?: ToastTone;
  /** The event: "Job queued", "Job failed". */
  readonly title: string;
  /** Names the job and the computer. */
  readonly text?: string;
  /** The action label: "View job", "View output". */
  readonly action?: string;
  readonly onAction?: () => void;
  /** Milliseconds before it dismisses itself; null keeps it. Danger toasts stay by default. */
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
}

/**
 * Shows toasts in the `tutti-toast-region`. Success, info and warning dismiss after 6s and pause
 * while hovered or focused; failures (danger) stay until dismissed (design system notifications).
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
    const duration = options.duration !== undefined ? options.duration : tone === 'danger' ? null : TOAST_DURATION_MS;
    if (duration !== null) {
      this.timers.set(id, { handle: null, remaining: duration, startedAt: 0 });
      this.resume(id);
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

  /** Stops the dismiss timer while the toast is hovered or focused. */
  pause(id: number): void {
    const timer = this.timers.get(id);
    if (!timer?.handle) return;
    clearTimeout(timer.handle);
    timer.handle = null;
    timer.remaining -= Date.now() - timer.startedAt;
  }

  /** Restarts the dismiss timer with the time it had left. */
  resume(id: number): void {
    const timer = this.timers.get(id);
    if (!timer || timer.handle) return;
    timer.startedAt = Date.now();
    timer.handle = setTimeout(() => this.dismiss(id), Math.max(0, timer.remaining));
  }

  clear(): void {
    for (const id of this.items().map((t) => t.id)) this.dismiss(id);
  }
}
