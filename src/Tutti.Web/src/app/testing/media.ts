// A controllable window.matchMedia for jsdom, which has none.
export interface FakeMedia {
  prefersDark: boolean;
  set(dark: boolean): void;
}

export function installFakeMedia(prefersDark = false): FakeMedia {
  const listeners = new Set<(e: MediaQueryListEvent) => void>();
  const media: FakeMedia = {
    prefersDark,
    set(dark: boolean) {
      media.prefersDark = dark;
      listeners.forEach((l) => l({ matches: dark, media: '(prefers-color-scheme: dark)' } as MediaQueryListEvent));
    },
  };
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: (query: string) => ({
      get matches() {
        return query.includes('dark') ? media.prefersDark : false;
      },
      media: query,
      onchange: null,
      addEventListener: (_: string, l: (e: MediaQueryListEvent) => void) => listeners.add(l),
      removeEventListener: (_: string, l: (e: MediaQueryListEvent) => void) => listeners.delete(l),
      addListener: () => undefined,
      removeListener: () => undefined,
      dispatchEvent: () => false,
    }),
  });
  return media;
}
