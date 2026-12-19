// Traces to: design system "Toolbar" (a row of controls for docs and the Issues Viewer)
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Toolbar } from './toolbar';

@Component({
  imports: [Toolbar],
  templateUrl: './toolbar.spec.host.html',
})
class Host {
  readonly label = signal<string | null>(null);
}

describe('Toolbar', () => {
  it('is the .toolbar block holding its controls in order', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const bar = fixture.nativeElement.querySelector('tutti-toolbar') as HTMLElement;
    expect(bar.classList).toContain('toolbar');
    expect(Array.from(bar.children).map((c) => c.id)).toEqual(['search', 'filter']);
    expect(bar.hasAttribute('role')).toBe(false);
  });

  it('becomes a labelled group when given a label', async () => {
    const fixture = TestBed.createComponent(Host);
    fixture.componentInstance.label.set('Filter issues');
    await fixture.whenStable();
    const bar = fixture.nativeElement.querySelector('tutti-toolbar') as HTMLElement;
    expect(bar.getAttribute('role')).toBe('group');
    expect(bar.getAttribute('aria-label')).toBe('Filter issues');
  });
});
