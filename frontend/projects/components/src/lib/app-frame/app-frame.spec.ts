// Traces to: L2-055 AC3 (one-screen frame from 992 px), L2-056 AC2 (skip link first)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AppFrame } from './app-frame';

@Component({
  imports: [AppFrame],
  templateUrl: './app-frame.spec.host.html',
})
class Host {
  readonly fixed = signal(false);
}

async function render() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const frame = fixture.nativeElement.querySelector('tutti-app-frame') as HTMLElement;
  return { fixture, host: fixture.componentInstance, frame };
}

describe('AppFrame', () => {
  it('is the .app block, with --fixed when the page is one screen tall', async () => {
    const { fixture, host, frame } = await render();
    expect(frame.classList).toContain('app');
    expect(frame.classList).not.toContain('app--fixed');
    host.fixed.set(true);
    await fixture.whenStable();
    expect(frame.classList).toContain('app--fixed');
  });

  it('starts with the skip link, then the header, then the main content', async () => {
    const { frame } = await render();
    const children = Array.from(frame.children).map((el) => el.tagName.toLowerCase());
    expect(children).toEqual(['tutti-skip-link', 'header', 'main']);
    expect(frame.querySelector('a.skip-link')?.getAttribute('href')).toBe('#main');
    expect(frame.querySelector('a.skip-link')?.textContent?.trim()).toBe('Skip to jobs');
  });
});
