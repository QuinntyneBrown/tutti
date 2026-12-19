// Traces to: L2-056
import { TestBed } from '@angular/core/testing';
import { Theme } from './theme';
import { installFakeMedia } from '../testing/media';

describe('Theme', () => {
  beforeEach(() => {
    localStorage.clear();
    delete document.documentElement.dataset['theme'];
  });

  // L2-056: the theme follows prefers-color-scheme.
  it('follows the OS setting, including when it changes', () => {
    const media = installFakeMedia(true);
    const theme = TestBed.inject(Theme);
    TestBed.tick();
    expect(theme.current()).toBe('dark');
    expect(document.documentElement.dataset['theme']).toBe('dark');

    media.set(false);
    TestBed.tick();
    expect(theme.current()).toBe('light');
    expect(document.documentElement.dataset['theme']).toBe('light');
  });

  // L2-056: ... and can be overridden.
  it('keeps an explicit choice across reloads and stops following the OS', () => {
    const media = installFakeMedia(false);
    TestBed.inject(Theme).toggle();
    TestBed.tick();
    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(localStorage.getItem('tutti-theme')).toBe('dark');

    media.set(false);
    TestBed.tick();
    expect(document.documentElement.dataset['theme']).toBe('dark');

    TestBed.resetTestingModule();
    TestBed.inject(Theme);
    TestBed.tick();
    expect(document.documentElement.dataset['theme']).toBe('dark');
  });
});
