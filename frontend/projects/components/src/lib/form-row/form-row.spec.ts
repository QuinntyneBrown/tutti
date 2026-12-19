// Traces to: L2-055 (fields side by side from 576 px, stacked on phones), the design system's Form layout page
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormRow, FormRowLayout } from './form-row';

@Component({
  imports: [FormRow],
  templateUrl: './form-row.spec.host.html',
})
class Host {
  readonly layout = signal<FormRowLayout>('2');
  readonly alignEnd = signal(false);
}

describe('FormRow', () => {
  it('is the form-row block with its layout and alignment modifiers', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const row = fixture.nativeElement.querySelector('tutti-form-row') as HTMLElement;
    expect(row.className).toBe('form-row');

    fixture.componentInstance.layout.set('3');
    fixture.componentInstance.alignEnd.set(true);
    await fixture.whenStable();
    expect(row.classList).toContain('form-row--3');
    expect(row.classList).toContain('form-row--end');

    fixture.componentInstance.layout.set('fill-auto');
    await fixture.whenStable();
    expect(row.classList).toContain('form-row--fill-auto');
    expect(row.classList).not.toContain('form-row--3');
  });
});
