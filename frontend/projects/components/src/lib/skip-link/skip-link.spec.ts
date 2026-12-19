// Traces to: L2-056 AC2 (skip link is the first focusable element and moves focus to main)
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SkipLink } from './skip-link';

@Component({
  imports: [SkipLink],
  templateUrl: './skip-link.spec.host.html',
})
class Host {}

describe('SkipLink', () => {
  afterEach(() => document.body.replaceChildren());

  it('is a link to #main that says "Skip to content" by default', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const link = fixture.nativeElement.querySelector('a.skip-link') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('#main');
    expect(link.textContent?.trim()).toBe('Skip to content');
  });

  it('moves focus to the target when activated', async () => {
    const fixture = TestBed.createComponent(Host);
    document.body.appendChild(fixture.nativeElement);
    await fixture.whenStable();
    const link = fixture.nativeElement.querySelector('a.skip-link') as HTMLAnchorElement;
    link.click();
    expect(document.activeElement?.id).toBe('main');
  });

  it('takes its own target and label', async () => {
    const fixture = TestBed.createComponent(SkipLink);
    fixture.componentRef.setInput('target', 'jobs-title');
    fixture.componentRef.setInput('label', 'Skip to jobs');
    await fixture.whenStable();
    const link = fixture.nativeElement.querySelector('a') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('#jobs-title');
    expect(link.textContent?.trim()).toBe('Skip to jobs');
  });
});
