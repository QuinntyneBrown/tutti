import { Injectable, signal } from '@angular/core';

export type ToastTone = 'info' | 'success' | 'warning' | 'danger';

export interface ToastInput {
  tone: ToastTone;
  title: string;
  text?: string;
  /** A link to a job; the detail drawer opens from `?job=<id>` (slice 026). */
  link?: { label: string; jobId: string };
}

export interface Toast extends ToastInput {
  id: number;
}

export const TOAST_MS = 6000;

/** Short confirmations shown in the toast region (L2-037); each leaves after six seconds. */
@Injectable({ providedIn: 'root' })
export class Toasts {
  private next = 1;
  readonly items = signal<Toast[]>([]);

  show(input: ToastInput): number {
    const toast = { ...input, id: this.next++ };
    this.items.update((all) => [...all, toast].slice(-3));
    setTimeout(() => this.dismiss(toast.id), TOAST_MS);
    return toast.id;
  }

  dismiss(id: number): void {
    this.items.update((all) => all.filter((t) => t.id !== id));
  }
}
