// Traces to: design system components/spinner.html (role="status" with a label, or aria-hidden beside text)
import { TestBed } from '@angular/core/testing';
import { Spinner } from './spinner';

async function render(inputs: Record<string, unknown> = {}) {
  const fixture = TestBed.createComponent(Spinner);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Spinner', () => {
  it('with a label is a status named for what is loading', async () => {
    const el = await render({ label: 'Loading jobs' });
    expect(el.classList).toContain('spinner');
    expect(el.getAttribute('role')).toBe('status');
    expect(el.getAttribute('aria-label')).toBe('Loading jobs');
    expect(el.hasAttribute('aria-hidden')).toBe(false);
  });

  it('without a label is hidden, because the text beside it says the same', async () => {
    const el = await render();
    expect(el.getAttribute('aria-hidden')).toBe('true');
    expect(el.hasAttribute('role')).toBe(false);
  });

  it('comes in a large size', async () => {
    const el = await render({ size: 'lg' });
    expect(el.classList).toContain('spinner--lg');
  });
});
