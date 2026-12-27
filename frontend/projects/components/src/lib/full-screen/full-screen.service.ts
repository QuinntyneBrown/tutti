import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { ToastService } from '../toast/toast.service';

const DESKTOP_POINTER = '(hover: hover) and (pointer: fine)';

/**
 * Full screen for the whole document (L2-267, L2-305). `active` is always read from
 * `document.fullscreenElement` on `fullscreenchange`, never assumed from our own request, so
 * Escape and browser controls stay right. `available` needs browser support and a desktop
 * pointer (fine and able to hover), not a window width.
 */
@Injectable({ providedIn: 'root' })
export class FullScreenService {
  private readonly doc = inject(DOCUMENT);
  private readonly toasts = inject(ToastService);

  private readonly desktop = signal(false);
  private readonly activeState = signal(this.read());
  private readonly availableState = signal(false);

  readonly active = this.activeState.asReadonly();
  readonly available = this.availableState.asReadonly();

  constructor() {
    const win = this.doc.defaultView;
    const query = win?.matchMedia?.(DESKTOP_POINTER);
    const refresh = () => {
      this.desktop.set(query?.matches ?? false);
      this.availableState.set(this.desktop() && this.doc.fullscreenEnabled === true);
    };
    refresh();
    query?.addEventListener?.('change', refresh);

    const onChange = () => this.activeState.set(this.read());
    const onError = () => this.refused();
    this.doc.addEventListener('fullscreenchange', onChange);
    this.doc.addEventListener('fullscreenerror', onError);
    inject(DestroyRef).onDestroy(() => {
      query?.removeEventListener?.('change', refresh);
      this.doc.removeEventListener('fullscreenchange', onChange);
      this.doc.removeEventListener('fullscreenerror', onError);
    });
  }

  /** Tablet mode works with touch alone. The desktop headers and graph still need a fine pointer. */
  canToggle(tablet: boolean): boolean {
    return tablet ? this.doc.fullscreenEnabled === true : this.available();
  }

  /** Enters full screen, or leaves it. A refusal raises one warning toast. */
  async toggle(tablet = false): Promise<void> {
    if (!this.canToggle(tablet)) return;
    try {
      if (this.read()) await this.doc.exitFullscreen();
      else if (tablet) await this.doc.documentElement.requestFullscreen({ navigationUI: 'hide' });
      else await this.doc.documentElement.requestFullscreen();
    } catch {
      this.refused();
    }
  }

  /**
   * Enters full screen for a view that also works without it, so a refusal is silent.
   * Resolves to whether this call started it.
   */
  async enter(): Promise<boolean> {
    if (!this.availableState() || this.read()) return false;
    this.quiet = true;
    try {
      await this.doc.documentElement.requestFullscreen();
      return true;
    } catch {
      // `fullscreenerror` can follow the rejection.
      this.lastRefusal = Date.now();
      return false;
    } finally {
      this.quiet = false;
    }
  }

  /** Leaves full screen, if the document is in it. Never throws. */
  async leave(): Promise<void> {
    if (!this.read()) return;
    try {
      await this.doc.exitFullscreen();
    } catch {
      // It already ended.
    }
  }

  private read(): boolean {
    return !!this.doc.fullscreenElement;
  }

  private quiet = false;
  private lastRefusal = 0;
  private refused(): void {
    if (this.quiet) return;
    // A refused request can both reject and fire fullscreenerror: say it once.
    const now = Date.now();
    if (now - this.lastRefusal < 500) return;
    this.lastRefusal = now;
    this.toasts.show({
      tone: 'warning',
      title: "Couldn't go full screen",
      text: "Your browser didn't allow it. You can keep working as before.",
    });
  }
}
