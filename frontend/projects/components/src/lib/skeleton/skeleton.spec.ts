// Traces to: design system components/skeleton.html (decorative pulsing blocks in the shape of what loads)
import { TestBed } from '@angular/core/testing';
import { Skeleton } from './skeleton';

async function render(inputs: Record<string, unknown> = {}) {
  const fixture = TestBed.createComponent(Skeleton);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Skeleton', () => {
  it('is a decorative text block by default', async () => {
    const el = await render();
    expect(el.classList).toContain('skeleton');
    expect(el.classList).toContain('skeleton--text');
    expect(el.getAttribute('aria-hidden')).toBe('true');
  });

  it.each(['title', 'tag', 'track', 'circle', 'ring'] as const)('takes the %s shape', async (shape) => {
    const el = await render({ shape });
    expect(el.classList).toContain(`skeleton--${shape}`);
  });

  it.each(['fill', 'w-2-3', 'w-3-4'] as const)('takes the %s width', async (width) => {
    const el = await render({ width });
    expect(el.classList).toContain(`skeleton--${width}`);
  });
});
