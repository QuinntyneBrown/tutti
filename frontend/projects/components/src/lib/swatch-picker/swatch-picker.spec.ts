// Traces to: L2-215 AC2, L2-056
import { TestBed } from '@angular/core/testing';
import { SwatchPicker, TUTTI_PALETTE_SWATCHES } from './swatch-picker';

describe('SwatchPicker', () => {
  it('renders named radio options, updates selected name and wraps arrow navigation', () => {
    const fixture = TestBed.createComponent(SwatchPicker);
    fixture.componentRef.setInput('swatches', TUTTI_PALETTE_SWATCHES.slice(0, 3));
    fixture.componentRef.setInput('value', TUTTI_PALETTE_SWATCHES[0].id);
    fixture.detectChanges();

    const radios = [...fixture.nativeElement.querySelectorAll('[role="radio"]')] as HTMLButtonElement[];
    expect(radios).toHaveLength(3);
    expect(fixture.nativeElement.querySelector('.swatch-picker__selected').textContent.trim()).toBe('Signal');

    radios[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toBe(TUTTI_PALETTE_SWATCHES[2].id);
    expect(fixture.nativeElement.querySelector('.swatch-picker__selected').textContent.trim()).toBe('Jade');
  });
});
