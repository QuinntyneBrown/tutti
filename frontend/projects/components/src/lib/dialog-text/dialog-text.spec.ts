// Traces to: design system dialog page (__text: the muted paragraphs of a confirmation).
import { TestBed } from '@angular/core/testing';
import { DialogText } from './dialog-text';

describe('DialogText', () => {
  it('is the dialog__text block', async () => {
    const fixture = TestBed.createComponent(DialogText);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).classList).toContain('dialog__text');
  });
});
