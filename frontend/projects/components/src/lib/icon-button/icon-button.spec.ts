// Traces to: L2-036 (header Settings and theme buttons), L2-056 AC2 (named, reachable controls)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IconButton } from './icon-button';

@Component({
  imports: [IconButton],
  templateUrl: './icon-button.spec.host.html',
})
class Host {}

describe('IconButton', () => {
  it('names itself from its label, as aria-label and tooltip', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const button = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    expect(button.type).toBe('button');
    expect(button.classList).toContain('icon-button');
    expect(button.getAttribute('aria-label')).toBe('Settings for this computer');
    expect(button.getAttribute('title')).toBe('Settings for this computer');
  });

  it('comes in the small size', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const small = fixture.nativeElement.querySelector('button.small') as HTMLButtonElement;
    expect(small.classList).toContain('icon-button--sm');
    const button = fixture.nativeElement.querySelector('button') as HTMLButtonElement;
    expect(button.classList).toContain('icon-button--md');
  });
});
