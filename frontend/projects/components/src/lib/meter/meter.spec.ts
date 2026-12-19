import { TestBed } from '@angular/core/testing';
import { Meter } from './meter';

async function render(value: number | null) {
  const fixture = TestBed.createComponent(Meter);
  fixture.componentRef.setInput('value', value);
  fixture.componentRef.setInput('label', "Kofi's ThinkPad CPU");
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Meter', () => {
  it('is a meter from 0 to 100 named by its label, with a bar and a percentage', async () => {
    const host = await render(69);
    expect(host.classList).toContain('meter');
    expect(host.getAttribute('role')).toBe('meter');
    expect(host.getAttribute('aria-label')).toBe("Kofi's ThinkPad CPU");
    expect(host.getAttribute('aria-valuenow')).toBe('69');
    expect(host.getAttribute('aria-valuemin')).toBe('0');
    expect(host.getAttribute('aria-valuemax')).toBe('100');
    const fill = host.querySelector('.meter__track .meter__fill') as HTMLElement;
    expect(fill.style.getPropertyValue('--value')).toBe('69%');
    expect(fill.classList).not.toContain('meter__fill--hot');
    expect(host.querySelector('.meter__value')?.textContent?.trim()).toBe('69%');
  });

  it('turns hot above 85%', async () => {
    const host = await render(86);
    expect(host.querySelector('.meter__fill')?.classList).toContain('meter__fill--hot');
  });

  it('shows an em dash and no meter when there is no value', async () => {
    const host = await render(null);
    expect(host.classList).toContain('meter__none');
    expect(host.classList).not.toContain('meter');
    expect(host.hasAttribute('role')).toBe(false);
    expect(host.textContent?.trim()).toBe('—');
  });
});
