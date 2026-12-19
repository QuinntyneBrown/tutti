// Traces to: design system components/progress.html (role="progressbar" with values when known)
import { TestBed } from '@angular/core/testing';
import { Progress } from './progress';

async function render(inputs: Record<string, unknown>) {
  const fixture = TestBed.createComponent(Progress);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  return { fixture, el, bar: el.querySelector('.progress__bar') as HTMLElement };
}

describe('Progress', () => {
  it('is a labelled progressbar whose bar width is the share done', async () => {
    const { el, bar } = await render({ label: '3 of 5 tasks', value: 3, max: 5 });
    expect(el.classList).toContain('progress');
    expect(el.getAttribute('role')).toBe('progressbar');
    expect(el.getAttribute('aria-label')).toBe('3 of 5 tasks');
    expect(el.getAttribute('aria-valuenow')).toBe('3');
    expect(el.getAttribute('aria-valuemin')).toBe('0');
    expect(el.getAttribute('aria-valuemax')).toBe('5');
    expect(bar.style.getPropertyValue('--value')).toBe('60%');
  });

  it('keeps the bar inside the track', async () => {
    const { bar } = await render({ label: 'Tasks', value: 140 });
    expect(bar.style.getPropertyValue('--value')).toBe('100%');
  });

  it('is indeterminate without a value, and has no values then', async () => {
    const { el } = await render({ label: 'Loading' });
    expect(el.classList).toContain('progress--indeterminate');
    expect(el.hasAttribute('aria-valuenow')).toBe(false);
  });

  it('takes the success tone', async () => {
    const { el } = await render({ label: 'Done', value: 100, tone: 'success' });
    expect(el.classList).toContain('progress--success');
  });
});
