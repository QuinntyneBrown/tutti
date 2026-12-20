import { DestroyRef, Injectable, inject, signal } from '@angular/core';

/** The current time, updated every second, for running timers (L2-036 AC1). */
@Injectable({ providedIn: 'root' })
export class Clock {
  readonly now = signal(Date.now());

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }
}

/** Elapsed time as m:ss, or h:mm:ss from an hour. */
export function duration(ms: number): string {
  const total = Math.max(0, Math.floor(ms / 1000));
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = String(total % 60).padStart(2, '0');
  return h > 0 ? `${h}:${String(m).padStart(2, '0')}:${s}` : `${m}:${s}`;
}

/** How long until something is due (L2-074 AC6): "40 s" under a minute, then minutes rounded up ("3 min"); null once it is due. */
export function waitFor(ms: number): string | null {
  const seconds = Math.ceil(ms / 1000);
  if (seconds <= 0) return null;
  return seconds < 60 ? `${seconds} s` : `${Math.ceil(seconds / 60)} min`;
}

/** A clock time (HH:MM) in the reader's own time zone. */
export function clockTime(iso: string | null | undefined): string {
  if (!iso) return '';
  return new Date(iso).toTimeString().slice(0, 5);
}

/** HH:MM:SS, for history lines. */
export function clockTimeSeconds(iso: string | null | undefined): string {
  if (!iso) return '';
  return new Date(iso).toTimeString().slice(0, 8);
}
