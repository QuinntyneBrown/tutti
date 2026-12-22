// Acceptance Test
// Traces to: L2-215 (AC1–AC4), L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  Form,
  FormField,
  RangeSlider,
  SwatchPicker,
  TUTTI_PALETTE_SWATCHES,
  type PaletteSwatch,
} from '@tutti/components';

@Component({
  imports: [Form, FormField, RangeSlider, SwatchPicker],
  templateUrl: './visual-controls.spec.host.html',
})
class Host {
  brightness = signal(125);
  sliderDisabled = signal(false);
  palette: readonly PaletteSwatch[] = [
    ...TUTTI_PALETTE_SWATCHES.slice(0, 3),
    { id: 'locked', name: 'Locked', color: '#45413b', disabled: true },
  ];
  seriesColor = signal<string | null>(TUTTI_PALETTE_SWATCHES[0].id);
  pickerDisabled = signal(false);
}

describe('RangeSlider and SwatchPicker (@tutti/components)', () => {
  afterEach(() => document.body.replaceChildren());

  function setup() {
    const fixture = TestBed.createComponent(Host);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement, host: fixture.componentInstance };
  }

  // L2-215 AC1: slider bounds, readout, keyboard/pointer updates, clamping and Reset.
  it('shows min/max bounds, updates readout, clamps out-of-range edits and resets to defaultValue', () => {
    const { fixture, root, host } = setup();
    const input = root.querySelector<HTMLInputElement>('input[type="range"]')!;
    const readout = root.querySelector<HTMLElement>('.range-slider__value')!;
    const reset = root.querySelector<HTMLButtonElement>('.range-slider__reset')!;
    const bounds = [...root.querySelectorAll('.range-slider__bounds span')].map((s) => s.textContent?.trim());

    expect(input.labels?.[0].textContent).toContain('Brightness');
    expect(input.min).toBe('0');
    expect(input.max).toBe('200');
    expect(input.step).toBe('5');
    expect(readout.textContent?.trim()).toBe('125%');
    expect(bounds).toEqual(['0%', '200%']);
    expect(reset.disabled).toBe(false);

    input.value = '160';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(host.brightness()).toBe(160);
    expect(readout.textContent?.trim()).toBe('160%');

    // Keyboard Home/End steps to min/max.
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'End' }));
    fixture.detectChanges();
    expect(host.brightness()).toBe(200);
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Home' }));
    fixture.detectChanges();
    expect(host.brightness()).toBe(0);

    // Reset restores defaultValue and disables itself once at default.
    reset.click();
    fixture.detectChanges();
    expect(host.brightness()).toBe(100);
    expect(readout.textContent?.trim()).toBe('100%');
    expect(reset.disabled).toBe(true);
  });

  // L2-215 AC2: constrained swatch picker exposes selected name, roving keyboard nav, skips disabled, allows clear.
  it('exposes selected swatch name, navigates with arrows skipping disabled swatches, and clears to inherited', () => {
    const { fixture, root, host } = setup();
    const group = root.querySelector<HTMLElement>('[role="radiogroup"]')!;
    const selectedName = () => root.querySelector<HTMLElement>('.swatch-picker__selected')!.textContent?.trim();
    const radios = () => [...group.querySelectorAll<HTMLButtonElement>('[role="radio"]')];

    expect(selectedName()).toBe(TUTTI_PALETTE_SWATCHES[0].name);
    expect(radios()[0].getAttribute('aria-checked')).toBe('true');
    expect(radios()[0].tabIndex).toBe(0);
    expect(radios()[1].tabIndex).toBe(-1);

    // ArrowRight moves focus and selects next enabled swatch.
    radios()[0].focus();
    radios()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
    fixture.detectChanges();
    expect(host.seriesColor()).toBe(TUTTI_PALETTE_SWATCHES[1].id);
    expect(selectedName()).toBe(TUTTI_PALETTE_SWATCHES[1].name);
    expect(document.activeElement).toBe(radios()[1]);

    // End skips the disabled swatch and lands on the last enabled option (Clear / Inherited).
    radios()[1].dispatchEvent(new KeyboardEvent('keydown', { key: 'End', bubbles: true }));
    fixture.detectChanges();
    expect(host.seriesColor()).toBeNull();
    expect(selectedName()).toBe('Inherited');

    // Clicking a disabled swatch does nothing.
    const disabledRadio = radios().find((b) => b.disabled)!;
    disabledRadio.click();
    fixture.detectChanges();
    expect(host.seriesColor()).toBeNull();

    // Clicking the third swatch selects it by name.
    radios()[2].click();
    fixture.detectChanges();
    expect(host.seriesColor()).toBe(TUTTI_PALETTE_SWATCHES[2].id);
    expect(selectedName()).toBe(TUTTI_PALETTE_SWATCHES[2].name);
  });
});
