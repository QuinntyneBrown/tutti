// Acceptance Test
// Traces to: L2-226 (AC1–AC4), L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  GaugeOptionsInspector,
  GaugeView,
  type GaugeOptions,
} from '@tutti/components';

@Component({
  imports: [GaugeView, GaugeOptionsInspector],
  templateUrl: './gauges.spec.host.html',
})
class Host {
  value = signal<number | null>(82);
  stale = signal(false);
  options = signal<GaugeOptions>({
    form: 'dial-filled',
    boundMode: 'fixed',
    min: 0,
    max: 100,
    warningHigh: 80,
    dangerHigh: 95,
    precision: 1,
  });
}

describe('GaugeView and GaugeOptionsInspector (@tutti/components)', () => {
  afterEach(() => document.body.replaceChildren());

  it('renders dial/vertical/inverted/horizontal forms, handles zero, out-of-range, invalid, stale and options changes', () => {
    const fixture = TestBed.createComponent(Host);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    const host = fixture.componentInstance;
    const gauge = root.querySelector('tutti-gauge-view')!;

    expect(gauge.textContent).toContain('82.0 °C');
    expect(gauge.textContent).toContain('Warning');

    // Zero renders as 0.0, not missing.
    host.value.set(0);
    fixture.detectChanges();
    expect(gauge.textContent).toContain('0.0 °C');
    expect(gauge.textContent).toContain('Nominal');

    // Out-of-range shows true value and Out of range text.
    host.value.set(125);
    fixture.detectChanges();
    expect(gauge.textContent).toContain('125.0 °C');
    expect(gauge.textContent).toContain('Out of range');

    // Invalid (NaN / null) renders em-dash and No reading.
    host.value.set(Number.NaN);
    fixture.detectChanges();
    expect(gauge.textContent).toContain('—');
    expect(gauge.textContent).toContain('No reading');

    // Stale displays Stale text.
    host.value.set(50);
    host.stale.set(true);
    fixture.detectChanges();
    expect(gauge.textContent).toContain('Stale');

    // Switching form in inspector to dial-needle, meter-vertical, meter-inverted and meter-horizontal.
    const formSelect = root.querySelector<HTMLSelectElement>('tutti-gauge-options-inspector select')!;
    for (const form of ['dial-needle', 'meter-vertical', 'meter-inverted', 'meter-horizontal'] as const) {
      formSelect.value = form;
      formSelect.dispatchEvent(new Event('change'));
      fixture.detectChanges();
      expect(host.options().form).toBe(form);
    }
    expect(gauge.querySelector('tutti-meter')).not.toBeNull();
  });
});
