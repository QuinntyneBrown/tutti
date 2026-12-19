// A controllable window.matchMedia for jsdom, which has none. It answers the
// prefers-color-scheme queries (dark and light) and tells each query's listeners.
export interface FakeMedia {
  prefersDark: boolean;
  set(dark: boolean): void;
}

type Listener = (e: MediaQueryListEvent) => void;

export function installFakeMedia(prefersDark = false): FakeMedia {
  const listeners = new Map<Listener, string>();
  const matches = (query: string) => {
    if (query.includes('dark')) return media.prefersDark;
    return query.includes('light') ? !media.prefersDark : false;
  };
  const media: FakeMedia = {
    prefersDark,
    set(dark: boolean) {
      media.prefersDark = dark;
      listeners.forEach((query, l) => l({ matches: matches(query), media: query } as MediaQueryListEvent));
    },
  };
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    writable: true,
    value: (query: string) => ({
      get matches() {
        return matches(query);
      },
      media: query,
      onchange: null,
      addEventListener: (_: string, l: Listener) => listeners.set(l, query),
      removeEventListener: (_: string, l: Listener) => listeners.delete(l),
      addListener: () => undefined,
      removeListener: () => undefined,
      dispatchEvent: () => false,
    }),
  });
  return media;
}
