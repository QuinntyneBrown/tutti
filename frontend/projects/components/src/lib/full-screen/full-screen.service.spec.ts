// Traces to: L2-267 (AC1-3, AC5, AC6): availability, state taken from the browser, refusal.
import { TestBed } from '@angular/core/testing';
import { ToastService } from '../toast/toast.service';
import { FullScreenService } from './full-screen.service';

type Doc = { fullscreenEnabled?: boolean; fullscreenElement?: Element | null };

let desktop: boolean;
let listeners: Array<() => void>;

function stub(options: { enabled?: boolean; desktop?: boolean } = {}) {
  desktop = options.desktop ?? true;
  listeners = [];
  vi.stubGlobal('matchMedia', (query: string) => ({
    get matches() {
      return query === '(hover: hover) and (pointer: fine)' && desktop;
    },
    media: query,
    addEventListener: (_: string, fn: () => void) => listeners.push(fn),
    removeEventListener: () => undefined,
  }));
  const doc = document as unknown as Doc;
  Object.defineProperty(doc, 'fullscreenEnabled', { value: options.enabled ?? true, configurable: true });
  Object.defineProperty(doc, 'fullscreenElement', { value: null, configurable: true, writable: true });
}

function enter(): void {
  (document as unknown as Doc).fullscreenElement = document.documentElement;
  document.dispatchEvent(new Event('fullscreenchange'));
}
function leave(): void {
  (document as unknown as Doc).fullscreenElement = null;
  document.dispatchEvent(new Event('fullscreenchange'));
}

describe('FullScreenService', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    delete (document as unknown as Record<string, unknown>)['fullscreenEnabled'];
    delete (document as unknown as Record<string, unknown>)['fullscreenElement'];
    delete (document as unknown as Record<string, unknown>)['exitFullscreen'];
    delete (document.documentElement as unknown as Record<string, unknown>)['requestFullscreen'];
  });

  it('is available with a fine hovering pointer and fullscreenEnabled', () => {
    stub();
    expect(TestBed.inject(FullScreenService).available()).toBe(true);
  });

  it('is unavailable when the browser does not support full screen', () => {
    stub({ enabled: false });
    expect(TestBed.inject(FullScreenService).available()).toBe(false);
  });

  it('is unavailable on a phone or tablet, and follows the pointer query', () => {
    stub({ desktop: false });
    const service = TestBed.inject(FullScreenService);
    expect(service.available()).toBe(false);
    desktop = true;
    listeners.forEach((fn) => fn());
    expect(service.available()).toBe(true);
  });

  it('requests full screen for the whole document and reports what the browser reports', async () => {
    stub();
    const request = vi.fn(async () => enter());
    document.documentElement.requestFullscreen = request;
    const service = TestBed.inject(FullScreenService);
    expect(service.active()).toBe(false);
    await service.toggle();
    expect(request).toHaveBeenCalledTimes(1);
    expect(service.active()).toBe(true);
  });

  it('leaves with exitFullscreen', async () => {
    stub();
    enter();
    const exit = vi.fn(async () => leave());
    (document as unknown as Record<string, unknown>)['exitFullscreen'] = exit;
    const service = TestBed.inject(FullScreenService);
    expect(service.active()).toBe(true);
    await service.toggle();
    expect(exit).toHaveBeenCalledTimes(1);
    expect(service.active()).toBe(false);
  });

  it('follows a leave that did not use the button, such as Escape', () => {
    stub();
    const service = TestBed.inject(FullScreenService);
    enter();
    expect(service.active()).toBe(true);
    leave();
    expect(service.active()).toBe(false);
  });

  it('does not assume the request worked, and shows one warning when it is refused', async () => {
    stub();
    document.documentElement.requestFullscreen = vi.fn(() => Promise.reject(new TypeError('denied')));
    const service = TestBed.inject(FullScreenService);
    await service.toggle();
    expect(service.active()).toBe(false);
    const toasts = TestBed.inject(ToastService).toasts();
    expect(toasts.length).toBe(1);
    expect(toasts[0].tone).toBe('warning');
    expect(toasts[0].title).toBe("Couldn't go full screen");
    expect(toasts[0].text).toBe("Your browser didn't allow it. You can keep working as before.");
  });

  it('shows one warning when fullscreenerror fires after a request that resolved', async () => {
    stub();
    document.documentElement.requestFullscreen = vi.fn(async () => {
      document.dispatchEvent(new Event('fullscreenerror'));
    });
    const service = TestBed.inject(FullScreenService);
    await service.toggle();
    expect(TestBed.inject(ToastService).toasts().length).toBe(1);
  });

  it('does nothing when unavailable', async () => {
    stub({ enabled: false });
    const request = vi.fn();
    document.documentElement.requestFullscreen = request;
    await TestBed.inject(FullScreenService).toggle();
    expect(request).not.toHaveBeenCalled();
  });
});
