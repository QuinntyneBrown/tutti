import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Button, Lockup, ThemeToggle } from '@tutti/components';

@Component({
  imports: [Lockup, Button, ThemeToggle],
  templateUrl: './component-library.spec.host.html',
})
class Host {}

// The application consumes the component library by its package name,
// straight from the library's source, with no separate library build.
describe('component library', () => {
  it('is importable from @tutti/components and renders its components', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('tutti-lockup [role="img"]')?.getAttribute('aria-label')).toBe(
      'Tutti',
    );
    expect(root.querySelector('button.button.button--primary')?.textContent?.trim()).toBe(
      'New job',
    );
    expect(root.querySelector('tutti-theme-toggle button')?.getAttribute('aria-label')).toMatch(
      /^Switch to (light|dark) theme$/,
    );
  });
});
