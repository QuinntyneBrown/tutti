// Traces to: L2-036 (header shows the Tutti lockup)
import { TestBed } from '@angular/core/testing';
import { Lockup } from './lockup';

describe('Lockup', () => {
  it('renders one image whose accessible name is "Tutti"', async () => {
    const fixture = TestBed.createComponent(Lockup);
    await fixture.whenStable();
    const images = fixture.nativeElement.querySelectorAll('[role="img"]');
    expect(images).toHaveLength(1);
    expect(images[0].getAttribute('aria-label')).toBe('Tutti');
  });

  it('draws the mark and the wordmark in theme colours, not fixed fills', async () => {
    const fixture = TestBed.createComponent(Lockup);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelectorAll('.lockup__node')).toHaveLength(5);
    expect(root.querySelector('.lockup__ring')).not.toBeNull();
    expect(root.querySelector('.lockup__letters')).not.toBeNull();
    expect(root.querySelector('.lockup__dot')).not.toBeNull();
    for (const el of Array.from(root.querySelectorAll('svg *'))) {
      const fill = el.getAttribute('fill');
      expect(fill === null || fill === 'none').toBe(true);
    }
  });

  it('comes in the large size and can sit on a surface', async () => {
    const fixture = TestBed.createComponent(Lockup);
    const host = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    expect(host.classList).toContain('lockup--md');
    expect(host.classList).not.toContain('lockup--on-surface');

    fixture.componentRef.setInput('size', 'lg');
    fixture.componentRef.setInput('surface', true);
    await fixture.whenStable();
    expect(host.classList).toContain('lockup--lg');
    expect(host.classList).toContain('lockup--on-surface');
  });
});
