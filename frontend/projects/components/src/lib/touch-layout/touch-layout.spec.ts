// Traces to: L2-297 AC5
import { TestBed } from '@angular/core/testing';
import { TouchLayout, type TouchPlaceEvent } from './touch-layout';

describe('TouchLayout', () => {
  it('says which place is open and how many things need the owner', async () => {
    const fixture = TestBed.createComponent(TouchLayout);
    fixture.componentRef.setInput('places', [
      { label: 'Now', href: '/tablet', icon: 'house', count: 2, current: true },
      { label: 'Jobs', href: '/tablet/jobs', icon: 'list-checks', count: 0 },
    ]);
    const taps: TouchPlaceEvent[] = [];
    fixture.componentInstance.navigate.subscribe((tap) => {
      tap.event.preventDefault();
      taps.push(tap);
    });
    await fixture.whenStable();
    const host = fixture.nativeElement as HTMLElement;
    const [now, jobs] = host.querySelectorAll('a');
    expect(now.getAttribute('aria-current')).toBe('page');
    expect(now.textContent).toContain('2 need you');
    expect(jobs.textContent?.trim()).toBe('Jobs');
    jobs.click();
    expect(taps.map((tap) => tap.place.href)).toEqual(['/tablet/jobs']);
  });

  it('moves the places to the right', async () => {
    const fixture = TestBed.createComponent(TouchLayout);
    fixture.componentRef.setInput('places', []);
    fixture.componentRef.setInput('side', 'right');
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).classList).toContain('touch-layout--right');
  });
});
