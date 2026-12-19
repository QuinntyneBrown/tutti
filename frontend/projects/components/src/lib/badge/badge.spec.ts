// Traces to: design system components/badge.html (a small toned label)
import { TestBed } from '@angular/core/testing';
import { Badge } from './badge';

async function render(inputs: Record<string, unknown> = {}) {
  const fixture = TestBed.createComponent(Badge);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Badge', () => {
  it('is a neutral .badge by default', async () => {
    const el = await render();
    expect(el.classList).toContain('badge');
    expect(Array.from(el.classList).filter((c) => c.startsWith('badge--'))).toEqual([]);
  });

  it.each(['info', 'success', 'warning', 'danger'] as const)('takes the %s tone', async (tone) => {
    const el = await render({ tone });
    expect(el.classList).toContain(`badge--${tone}`);
  });

  it('shows a count in the --count shape', async () => {
    const el = await render({ count: true });
    expect(el.classList).toContain('badge--count');
  });
});
