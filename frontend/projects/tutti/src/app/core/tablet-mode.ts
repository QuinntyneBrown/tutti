import { DOCUMENT, DestroyRef, Injectable, effect, inject, signal } from '@angular/core';
import { FullScreenService } from '@tutti/components';
import { THIS_DEVICE } from './this-device';

export type TextSize = 'large' | 'larger' | 'largest';
export type Side = 'left' | 'right';

const KEY = 'tutti-tablet';

/** What this device remembers of tablet mode. */
interface Remembered {
  on?: boolean;
  textSize?: TextSize;
  side?: Side;
  keepAwake?: boolean;
}

/**
 * Tablet mode on this device (L2-297 AC2, L2-302): whether Tutti opens in it, and how it is set up.
 * The size of everything follows `data-density` and `data-text-size` on `<html>`, which are there only
 * while a tablet page is open, as is the lock that keeps the screen on.
 */
@Injectable({ providedIn: 'root' })
export class TabletMode {
  private readonly document = inject(DOCUMENT);
  private readonly screen = inject(FullScreenService);
  private readonly window = this.document.defaultView;
  private readonly remembered = this.read();
  /** Tutti opens in tablet mode on this device. */
  readonly on = signal(this.remembered.on === true);
  /** A tablet page is open. */
  readonly active = signal(false);
  /** Only the computer running Tutti has a desktop to return to (L2-304, L2-306). */
  readonly canLeave = inject(THIS_DEVICE) === 'owner';
  readonly textSize = signal<TextSize>(this.remembered.textSize ?? 'large');
  readonly side = signal<Side>(this.remembered.side ?? 'left');
  readonly keepAwake = signal(this.remembered.keepAwake !== false);
  /** Whether the browser can keep the screen on. */
  readonly canKeepAwake = !!this.window && 'wakeLock' in this.window.navigator;
  private lock?: Promise<WakeLockSentinel | undefined>;

  constructor() {
    effect(() => {
      const { dataset } = this.document.documentElement;
      if (this.active()) {
        dataset['density'] = 'tablet';
        dataset['textSize'] = this.textSize();
      } else {
        delete dataset['density'];
        delete dataset['textSize'];
      }
    });
    effect(() => this.holdScreen(this.active() && this.keepAwake()));
    // The browser lets go of the screen while the page is hidden.
    const resume = () => {
      if (this.document.visibilityState !== 'visible') return;
      this.holdScreen(false);
      this.holdScreen(this.active() && this.keepAwake());
    };
    this.document.addEventListener('visibilitychange', resume);
    inject(DestroyRef).onDestroy(() => {
      this.document.removeEventListener('visibilitychange', resume);
      this.holdScreen(false);
    });
  }

  enter(): void {
    this.change({ on: true });
    this.active.set(true);
  }

  /** Both desktop shortcuts keep the tablet preferences. The shell releases the wake lock on exit. */
  leave(): void {
    if (!this.canLeave) return;
    this.change({ on: false });
    void this.screen.leave();
  }

  /** Applies a choice at once and keeps it on this device. */
  change({ on, textSize, side, keepAwake }: Remembered): void {
    if (on !== undefined) this.on.set(on);
    if (textSize) this.textSize.set(textSize);
    if (side) this.side.set(side);
    if (keepAwake !== undefined) this.keepAwake.set(keepAwake);
    const state: Remembered = { on: this.on(), textSize: this.textSize(), side: this.side(), keepAwake: this.keepAwake() };
    try {
      this.window?.localStorage.setItem(KEY, JSON.stringify(state));
    } catch {
      // Private browsing can block storage. The choice still works until the page is closed.
    }
  }

  private holdScreen(hold: boolean): void {
    if (!this.canKeepAwake || hold === !!this.lock) return;
    if (hold) {
      // It is refused when the battery is low, for example. The device decides then.
      this.lock = this.window!.navigator.wakeLock.request('screen').catch(() => undefined);
    } else {
      void this.lock!.then((lock) => lock?.release()).catch(() => undefined);
      this.lock = undefined;
    }
  }

  private read(): Remembered {
    try {
      const value: unknown = JSON.parse(this.window?.localStorage.getItem(KEY) ?? '{}');
      return value && typeof value === 'object' ? (value as Remembered) : {};
    } catch {
      return {};
    }
  }
}
