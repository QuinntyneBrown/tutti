// Traces to: L2-056 (dark default, follows the OS, toggle remembered on this computer — AC6)
import { TestBed } from '@angular/core/testing';
import { ThemeToggle } from './theme-toggle';
import { THEME_STORAGE_KEY } from '../theme/theme.service';

function preferLight(light: boolean) {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: light && query === '(prefers-color-scheme: light)',
    media: query,
    addEventListener: () => undefined,
    removeEventListener: () => undefined,
  }));
}

async function render() {
  const fixture = TestBed.createComponent(ThemeToggle);
  await fixture.whenStable();
  const button = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
  return { fixture, button };
}

describe('ThemeToggle', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
  });

  it('defaults to dark when nothing is stored and the OS does not prefer light', async () => {
    preferLight(false);
    const { button } = await render();
    expect(button.getAttribute('aria-label')).toBe('Switch to light theme');
  });

  it('follows an OS preference for light when nothing is stored', async () => {
    preferLight(true);
    const { button } = await render();
    expect(button.getAttribute('aria-label')).toBe('Switch to dark theme');
  });

  it('flips data-theme on <html> and remembers the choice on this computer', async () => {
    preferLight(false);
    const { fixture, button } = await render();

    button.click();
    await fixture.whenStable();
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('light');
    expect(button.getAttribute('aria-label')).toBe('Switch to dark theme');

    button.click();
    await fixture.whenStable();
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
  });

  it('keeps the chosen theme after a reload', async () => {
    preferLight(false);
    localStorage.setItem(THEME_STORAGE_KEY, 'light');
    const { button } = await render();
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    expect(button.getAttribute('aria-label')).toBe('Switch to dark theme');
  });

  it('is a ghost icon button with a hidden sun in dark and moon in light', async () => {
    preferLight(false);
    const { fixture, button } = await render();
    expect(button.classList).toContain('icon-button');
    expect(button.classList).toContain('theme-toggle');
    expect(button.getAttribute('title')).toBe('Switch to light theme');
    expect(button.querySelector('tutti-icon')?.classList).toContain('theme-toggle__sun');
    expect(button.querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');

    button.click();
    await fixture.whenStable();
    expect(button.querySelector('tutti-icon')?.classList).toContain('theme-toggle__moon');
  });
});
