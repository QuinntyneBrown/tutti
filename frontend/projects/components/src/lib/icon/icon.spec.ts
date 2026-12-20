import { TestBed } from '@angular/core/testing';
import { Icon } from './icon';

describe('Icon', () => {
  it('draws the named icon, hidden from assistive technology', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'settings');
    await fixture.whenStable();
    const svg = fixture.nativeElement.querySelector('svg') as SVGSVGElement;
    expect(svg.getAttribute('aria-hidden')).toBe('true');
    expect(svg.classList).toContain('icon');
    expect(svg.querySelectorAll('path, circle').length).toBeGreaterThan(0);
  });
});

describe('Icon set', () => {
  // L2-040: Leave factory carries Lucide's log-out icon (MP SettingsDrawer).
  it('draws log-out for Leave factory', async () => {
    const fixture = TestBed.createComponent(Icon);
    fixture.componentRef.setInput('name', 'log-out');
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelectorAll('svg path').length).toBe(3);
  });
});
