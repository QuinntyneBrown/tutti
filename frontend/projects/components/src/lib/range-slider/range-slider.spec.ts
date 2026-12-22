// Traces to: L2-215 AC1, L2-056
import { TestBed } from '@angular/core/testing';
import { RangeSlider } from './range-slider';

describe('RangeSlider', () => {
  it('clamps value, updates aria-valuetext and resets to defaultValue', () => {
    const fixture = TestBed.createComponent(RangeSlider);
    fixture.componentRef.setInput('label', 'Opacity');
    fixture.componentRef.setInput('min', 0);
    fixture.componentRef.setInput('max', 100);
    fixture.componentRef.setInput('defaultValue', 100);
    fixture.componentRef.setInput('unit', '%');
    fixture.componentRef.setInput('value', 150);
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('input[type="range"]') as HTMLInputElement;
    expect(input.getAttribute('aria-valuetext')).toBe('100%');
    expect((fixture.nativeElement.querySelector('.range-slider__reset') as HTMLButtonElement).disabled).toBe(true);

    input.value = '40';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toBe(40);
    expect(input.getAttribute('aria-valuetext')).toBe('40%');
    const reset = fixture.nativeElement.querySelector('.range-slider__reset') as HTMLButtonElement;
    expect(reset.disabled).toBe(false);
    reset.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.value()).toBe(100);
  });
});
