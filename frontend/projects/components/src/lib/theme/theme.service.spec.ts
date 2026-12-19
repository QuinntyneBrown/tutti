// Traces to: L2-056 (dark default, follows prefers-color-scheme, the toggle overrides it and is kept — AC6)
import { TestBed } from '@angular/core/testing';
import { THEME_STORAGE_KEY, ThemeService } from './theme.service';

/** A matchMedia stand-in whose light preference the test flips, telling listeners. */
function fakeMedia(prefersLight: boolean) {
  const listeners = new Set<(e: { matches: boolean }) => void>();
  let light = prefersLight;
  vi.stubGlobal('matchMedia', (query: string) => ({
    get matches() {
      return query === '(prefers-color-scheme: light)' ? light : !light;
    },
    media: query,
    addEventListener: (_: string, l: (e: { matches: boolean }) => void) => listeners.add(l),
    removeEventListener: (_: string, l: (e: { matches: boolean }) => void) => listeners.delete(l),
  }));
  return {
    set(next: boolean) {
      light = next;
      listeners.forEach((l) => l({ matches: next }));
    },
  };
}

describe('ThemeService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
  });

  it('follows the OS setting while nothing is chosen, including when it changes', () => {
    const media = fakeMedia(false);
    const themes = TestBed.inject(ThemeService);
    expect(themes.theme()).toBe('dark');

    media.set(true);
    expect(themes.theme()).toBe('light');
    media.set(false);
    expect(themes.theme()).toBe('dark');
    // Nothing chosen: the tokens follow the OS by themselves; no theme is forced.
    expect(document.documentElement.hasAttribute('data-theme')).toBe(false);
  });

  it('keeps an explicit choice across reloads and stops following the OS', () => {
    const media = fakeMedia(true);
    TestBed.inject(ThemeService).toggle();
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');

    media.set(true);
    expect(TestBed.inject(ThemeService).theme()).toBe('dark');

    TestBed.resetTestingModule();
    document.documentElement.removeAttribute('data-theme');
    const reloaded = TestBed.inject(ThemeService);
    expect(reloaded.theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
  });
});
