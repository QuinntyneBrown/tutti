// Traces to: L2-037 (dialog actions), the design system's Form layout page
import { TestBed } from '@angular/core/testing';
import { FormActions } from './form-actions';

describe('FormActions', () => {
  it('is the form-actions block', async () => {
    const fixture = TestBed.createComponent(FormActions);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).classList).toContain('form-actions');
  });
});
