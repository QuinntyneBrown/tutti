// Traces to: L2-293
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SortHeader, type Sort } from './sort-header';

@Component({ templateUrl: './sort-header.spec.host.html', imports: [SortHeader] })
class Host {
  readonly sort = signal<Sort>({ key: 'name', direction: 'asc' });
}

describe('SortHeader', () => {
  it('sorts by its column, reverses when chosen again and marks only the sorted column', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const [name, jobs] = (fixture.nativeElement as HTMLElement).querySelectorAll('th');
    expect(name.getAttribute('aria-sort')).toBe('ascending');
    expect(jobs.hasAttribute('aria-sort')).toBe(false);
    jobs.querySelector('button')!.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.sort()).toEqual({ key: 'jobs', direction: 'desc' });
    expect(jobs.getAttribute('aria-sort')).toBe('descending');
    expect(name.hasAttribute('aria-sort')).toBe(false);
    jobs.querySelector('button')!.click();
    await fixture.whenStable();
    expect(jobs.getAttribute('aria-sort')).toBe('ascending');
  });
});
