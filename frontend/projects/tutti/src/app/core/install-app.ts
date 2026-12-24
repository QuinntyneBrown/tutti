import { DOCUMENT, DestroyRef, Injectable, computed, inject, signal } from '@angular/core';

/** The browser's offer to install the app (Chromium); it can prompt once. */
interface InstallPromptEvent extends Event {
  prompt(): Promise<unknown>;
  readonly userChoice: Promise<unknown>;
}

/** The display modes of an app that is already in a window of its own. */
const APP_MODES = ['standalone', 'minimal-ui', 'fullscreen'].map((mode) => `(display-mode: ${mode})`);

/** Whether Settings can offer Install Tutti (L2-266), from the browser's install events and display mode. */
@Injectable({ providedIn: 'root' })
export class InstallStore {
  private readonly view = inject(DOCUMENT).defaultView!;
  private readonly prompt = signal<InstallPromptEvent | null>(null);
  private readonly inApp = signal(false);
  private readonly pending = signal(false);

  readonly offered = computed(() => this.prompt() !== null && !this.inApp());
  /** The browser's own prompt is open. */
  readonly busy = this.pending.asReadonly();

  constructor() {
    const media = APP_MODES.map((query) => this.view.matchMedia?.(query)).filter(Boolean);
    const shown = () => this.inApp.set(media.some((list) => list.matches));
    const offer = (event: Event) => {
      event.preventDefault(); // Tutti offers it in Settings instead
      this.prompt.set(event as InstallPromptEvent);
    };
    const installed = () => this.prompt.set(null);
    shown();
    media.forEach((list) => list.addEventListener?.('change', shown));
    this.view.addEventListener('beforeinstallprompt', offer);
    this.view.addEventListener('appinstalled', installed);
    inject(DestroyRef).onDestroy(() => {
      media.forEach((list) => list.removeEventListener?.('change', shown));
      this.view.removeEventListener('beforeinstallprompt', offer);
      this.view.removeEventListener('appinstalled', installed);
    });
  }

  async install(): Promise<void> {
    const event = this.prompt();
    if (!event || this.pending()) return;
    this.pending.set(true);
    try {
      await event.prompt();
      await event.userChoice;
    } catch {
      // The browser would not show its prompt; its offer is spent either way.
    } finally {
      this.pending.set(false);
      if (this.prompt() === event) this.prompt.set(null);
    }
  }
}
