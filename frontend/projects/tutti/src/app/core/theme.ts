import { DestroyRef, Injectable, effect, inject, signal, computed } from '@angular/core';
import { DOCUMENT } from '@angular/common';

export type ThemeName = 'light' | 'dark';
const STORAGE_KEY = 'tutti-theme';
const QUERY = '(prefers-color-scheme: dark)';

/**
 * L2-056: the theme follows prefers-color-scheme until the person picks one
 * with the toggle; the choice is then kept in localStorage on this computer.
 * The effective theme is written to <html data-theme>, which tokens.css reads.
 */
@Injectable({ providedIn: 'root' })
export class Theme {
  private readonly document = inject(DOCUMENT);
  private readonly media = this.document.defaultView?.matchMedia?.(QUERY);
  private readonly system = signal<ThemeName>(this.media?.matches ? 'dark' : 'light');
  private readonly chosen = signal<ThemeName | null>(readStored());

  readonly current = computed<ThemeName>(() => this.chosen() ?? this.system());

  constructor() {
    const onChange = (e: MediaQueryListEvent) => this.system.set(e.matches ? 'dark' : 'light');
    this.media?.addEventListener('change', onChange);
    inject(DestroyRef).onDestroy(() => this.media?.removeEventListener('change', onChange));
    effect(() => {
      this.document.documentElement.dataset['theme'] = this.current();
    });
  }

  toggle(): void {
    const next: ThemeName = this.current() === 'dark' ? 'light' : 'dark';
    this.chosen.set(next);
    try {
      localStorage.setItem(STORAGE_KEY, next);
    } catch {
      // Private mode: the choice lasts for this page only.
    }
  }
}

function readStored(): ThemeName | null {
  try {
    const value = localStorage.getItem(STORAGE_KEY);
    return value === 'light' || value === 'dark' ? value : null;
  } catch {
    return null;
  }
}
