import { TestBed } from '@angular/core/testing';
import { Slots } from './slots';

describe('Slots', () => {
  it('draws one pip per slot, busy ones filled, and says busy of total in words', async () => {
    const fixture = TestBed.createComponent(Slots);
    fixture.componentRef.setInput('used', 1);
    fixture.componentRef.setInput('total', 2);
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.classList).toContain('slots');
    expect(host.getAttribute('role')).toBe('img');
    expect(host.getAttribute('aria-label')).toBe('1 of 2 slots busy');
    const cells = host.querySelectorAll('.slots__pips .slots__cell');
    expect(cells.length).toBe(2);
    expect(cells[0].classList).toContain('slots__cell--busy');
    expect(cells[1].classList).not.toContain('slots__cell--busy');
    expect(host.querySelector('.slots__pips')?.getAttribute('aria-hidden')).toBe('true');
    const count = host.querySelector('.slots__count')!;
    expect(count.textContent?.trim()).toBe('1/2');
    expect(count.getAttribute('aria-hidden')).toBe('true');
  });

  // A computer that does not report its slot count yet: the busy count and an em dash.
  it('reads "<used> slots busy" with no pips when the total is not known', async () => {
    const fixture = TestBed.createComponent(Slots);
    fixture.componentRef.setInput('used', 1);
    fixture.componentRef.setInput('total', null);
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.getAttribute('aria-label')).toBe('1 slot busy');
    expect(host.querySelectorAll('.slots__cell').length).toBe(0);
    expect(host.querySelector('.slots__count')?.textContent?.trim()).toBe('1/—');
  });
});
