// Traces to: L2-267 (AC1, AC2, AC3, AC5): the header button, its name, pressed state and tooltip.
import { TestBed } from '@angular/core/testing';
import { FullScreenToggle, TABLET_FULL_SCREEN } from './full-screen-toggle';

type Doc = { fullscreenEnabled?: boolean; fullscreenElement?: Element | null };

function stub(enabled: boolean, fine = true) {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: fine && query === '(hover: hover) and (pointer: fine)',
    media: query,
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
  }));
  Object.defineProperty(document, 'fullscreenEnabled', { value: enabled, configurable: true });
  Object.defineProperty(document, 'fullscreenElement', { value: null, configurable: true, writable: true });
  document.documentElement.requestFullscreen = vi.fn(async () => {
    (document as unknown as Doc).fullscreenElement = document.documentElement;
    document.dispatchEvent(new Event('fullscreenchange'));
  });
  (document as unknown as Record<string, unknown>)['exitFullscreen'] = vi.fn(async () => {
    (document as unknown as Doc).fullscreenElement = null;
    document.dispatchEvent(new Event('fullscreenchange'));
  });
}

async function render() {
  const fixture = TestBed.createComponent(FullScreenToggle);
  await fixture.whenStable();
  const button = () => fixture.nativeElement.querySelector('button') as HTMLButtonElement | null;
  return { fixture, button };
}

describe('FullScreenToggle', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    for (const key of ['fullscreenEnabled', 'fullscreenElement', 'exitFullscreen'])
      delete (document as unknown as Record<string, unknown>)[key];
    delete (document.documentElement as unknown as Record<string, unknown>)['requestFullscreen'];
  });

  it('is named Full screen, unpressed, with the tooltip Enter full screen', async () => {
    stub(true);
    const { button } = await render();
    const b = button()!;
    expect(b.getAttribute('aria-label')).toBe('Full screen');
    expect(b.getAttribute('aria-pressed')).toBe('false');
    expect(b.getAttribute('title')).toBe('Enter full screen');
    expect(b.querySelector('tutti-icon')?.classList).toContain('full-screen-toggle__enter');
  });

  it('presses and offers to leave once full screen, and restores on the second choice', async () => {
    stub(true);
    const { fixture, button } = await render();
    button()!.click();
    await fixture.whenStable();
    expect(button()!.getAttribute('aria-pressed')).toBe('true');
    expect(button()!.getAttribute('title')).toBe('Exit full screen');
    expect(button()!.getAttribute('aria-label')).toBe('Full screen');
    expect(button()!.querySelector('tutti-icon')?.classList).toContain('full-screen-toggle__exit');
    button()!.click();
    await fixture.whenStable();
    expect(button()!.getAttribute('aria-pressed')).toBe('false');
    expect(button()!.getAttribute('title')).toBe('Enter full screen');
  });

  it('shows the real state after the browser leaves full screen', async () => {
    stub(true);
    const { fixture, button } = await render();
    button()!.click();
    await fixture.whenStable();
    (document as unknown as Doc).fullscreenElement = null;
    document.dispatchEvent(new Event('fullscreenchange'));
    await fixture.whenStable();
    expect(button()!.getAttribute('aria-pressed')).toBe('false');
  });

  it('renders nothing where full screen is unsupported', async () => {
    stub(false);
    const { fixture, button } = await render();
    expect(button()).toBeNull();
    expect((fixture.nativeElement as HTMLElement).children.length).toBe(0);
  });

  it('renders nothing without a fine hovering pointer', async () => {
    stub(true, false);
    const { button } = await render();
    expect(button()).toBeNull();
  });

  // L2-305 AC1, AC2
  it('offers full screen on touch in the tablet shell and asks to hide browser navigation', async () => {
    stub(true, false);
    TestBed.configureTestingModule({ providers: [{ provide: TABLET_FULL_SCREEN, useValue: true }] });
    const { fixture, button } = await render();
    button()!.click();
    await fixture.whenStable();
    expect(document.documentElement.requestFullscreen).toHaveBeenCalledWith({ navigationUI: 'hide' });
    expect(button()!.getAttribute('aria-pressed')).toBe('true');
    expect(button()!.querySelector('.full-screen-toggle__exit')).not.toBeNull();
  });
});
