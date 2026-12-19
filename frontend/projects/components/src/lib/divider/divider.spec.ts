// Traces to: design system components/divider.html (<hr> semantics; role="separator" for vertical rules)
import { TestBed } from '@angular/core/testing';
import { Divider } from './divider';

async function render(inputs: Record<string, unknown> = {}) {
  const fixture = TestBed.createComponent(Divider);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Divider', () => {
  it('is a horizontal separator by default', async () => {
    const el = await render();
    expect(el.classList).toContain('divider');
    expect(el.classList).toContain('divider--horizontal');
    expect(el.getAttribute('role')).toBe('separator');
    expect(el.getAttribute('aria-orientation')).toBe('horizontal');
  });

  it('draws a vertical rule between controls', async () => {
    const el = await render({ orientation: 'vertical' });
    expect(el.classList).toContain('divider--vertical');
    expect(el.getAttribute('aria-orientation')).toBe('vertical');
  });

  it('when decorative, is hidden from assistive technology', async () => {
    const el = await render({ decorative: true });
    expect(el.getAttribute('role')).toBe('presentation');
    expect(el.getAttribute('aria-hidden')).toBe('true');
    expect(el.hasAttribute('aria-orientation')).toBe(false);
  });
});
