import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { ToastService } from '../toast/toast.service';

const DESKTOP_POINTER = '(hover: hover) and (pointer: fine)';

/**
 * Full screen for the whole document (L2-267). `active` is always read from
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

  /** Enters full screen, or leaves it. Never throws: a refusal raises one warning toast. */
  async toggle(): Promise<void> {
    if (!this.availableState()) return;
    try {
      if (this.read()) await this.doc.exitFullscreen();
      else await this.doc.documentElement.requestFullscreen();
    } catch {
      this.refused();
    }
  }

  private read(): boolean {
    return !!this.doc.fullscreenElement;
  }

  private lastRefusal = 0;
  private refused(): void {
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
