// Traces to: L2-036 (header shows the Tutti brand), L2-056 (theme-aware)
import { TestBed } from '@angular/core/testing';
import { Mark } from './mark';

describe('Mark', () => {
  it('is an image named "Tutti" with five Signal nodes on one ring', async () => {
    const fixture = TestBed.createComponent(Mark);
    await fixture.whenStable();
    const svg = fixture.nativeElement.querySelector('svg') as SVGSVGElement;
    expect(svg.getAttribute('role')).toBe('img');
    expect(svg.getAttribute('aria-label')).toBe('Tutti');
    expect(svg.querySelectorAll('.mark__ring')).toHaveLength(1);
    expect(svg.querySelectorAll('.mark__node')).toHaveLength(5);
  });

  it('takes its size from the size input', async () => {
    const fixture = TestBed.createComponent(Mark);
    fixture.componentRef.setInput('size', 40);
    await fixture.whenStable();
    const svg = fixture.nativeElement.querySelector('svg') as SVGSVGElement;
    expect(svg.getAttribute('width')).toBe('40');
    expect(svg.getAttribute('height')).toBe('40');
  });

  it('can sit on a surface, giving its nodes a surface halo', async () => {
    const fixture = TestBed.createComponent(Mark);
    fixture.componentRef.setInput('surface', true);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).classList).toContain('mark--on-surface');
  });
});
