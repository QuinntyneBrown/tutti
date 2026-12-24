import { DOCUMENT, DestroyRef, Injectable, inject, signal } from '@angular/core';

export type Theme = 'light' | 'dark';

/** localStorage key that remembers the chosen theme on this computer (L2-056 AC6). */
export const THEME_STORAGE_KEY = 'tutti-theme';

/** Each theme's canvas colour (--color-bg-canvas), for the browser's frame (L2-266). */
const CANVAS: Record<Theme, string> = { dark: '#0e0d12', light: '#f6f3ee' };

/**
 * The page theme. Dark is the default; with nothing stored it follows the OS
 * (prefers-color-scheme), including when the OS setting changes, and leaves
 * <html> alone because the tokens follow the OS by themselves. A choice is
 * written to <html data-theme> and to localStorage, and restored on the next load.
 * It also colours the theme-color metas, which otherwise follow the OS by their media queries.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly state = signal<Theme>(this.initial());

  readonly theme = this.state.asReadonly();

  private chosen = this.stored() !== null;

  constructor() {
    if (this.chosen) {
      this.apply(this.state());
    }
    const media = this.document.defaultView?.matchMedia?.('(prefers-color-scheme: light)');
    const onChange = (event: { matches: boolean }) => {
      if (!this.chosen) this.state.set(event.matches ? 'light' : 'dark');
    };
    media?.addEventListener?.('change', onChange);
    inject(DestroyRef).onDestroy(() => media?.removeEventListener?.('change', onChange));
  }

  set(theme: Theme): void {
    this.chosen = true;
    this.state.set(theme);
    this.apply(theme);
    try {
      this.document.defaultView?.localStorage.setItem(THEME_STORAGE_KEY, theme);
    } catch {
      // Storage can be unavailable (private mode); the choice still applies to this page.
    }
  }

  toggle(): void {
    this.set(this.state() === 'dark' ? 'light' : 'dark');
  }

  private initial(): Theme {
    const stored = this.stored();
    if (stored) {
      return stored;
    }
    const prefersLight = this.document.defaultView?.matchMedia?.(
      '(prefers-color-scheme: light)',
    ).matches;
    return prefersLight ? 'light' : 'dark';
  }

  private stored(): Theme | null {
    try {
      const value = this.document.defaultView?.localStorage.getItem(THEME_STORAGE_KEY);
      return value === 'light' || value === 'dark' ? value : null;
    } catch {
      return null;
    }
  }

  private apply(theme: Theme): void {
    this.document.documentElement.setAttribute('data-theme', theme);
    this.document
      .querySelectorAll('meta[name="theme-color"]')
      .forEach((meta) => meta.setAttribute('content', CANVAS[theme]));
  }
}
