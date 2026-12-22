// Acceptance Test
// Traces to: L2-223 (AC1–AC4), L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  AutoflowView,
  LatestTable,
  LatestTableSet,
  type LatestSample,
  type LatestSource,
  type TimeBounds,
} from '@tutti/components';

@Component({
  imports: [LatestTable, LatestTableSet, AutoflowView],
  templateUrl: './latest-values.spec.host.html',
})
class Host {
  sources = signal<readonly LatestSource[]>([
    { id: 'v', name: 'Bus Voltage', unit: 'V', group: 'Power' },
    { id: 't', name: 'Cabin Temp', unit: '°C', group: 'Thermal' },
  ]);
  samples = signal<readonly LatestSample[]>([
    { sourceId: 'v', timestamp: 2000, value: 28.4 },
    { sourceId: 'v', timestamp: 1000, value: 27.1 }, // older sample must not overwrite 28.4
    { sourceId: 't', timestamp: 1500, value: 24.0, limit: 'warning', stale: true },
  ]);
  bounds = signal<TimeBounds | null>(null);
}

describe('LatestTable, LatestTableSet and AutoflowView (@tutti/components)', () => {
  afterEach(() => document.body.replaceChildren());

  it('keeps the newest in-bounds sample, ignores older updates, handles bounds changes and source removal', () => {
    const fixture = TestBed.createComponent(Host);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    const host = fixture.componentInstance;

    const single = root.querySelector('tutti-latest-table')!;
    expect(single.textContent).toContain('28.4 V');
    expect(single.textContent).not.toContain('27.1 V');
    expect(single.textContent).toContain('Warning');
    expect(single.textContent).toContain('Stale');

    const grouped = root.querySelector('tutti-latest-table-set')!;
    expect(grouped.querySelectorAll('.latest-set__group').length).toBe(2);

    const flow = root.querySelector('tutti-autoflow-view')!;
    expect(flow.querySelectorAll('.autoflow__item').length).toBe(2);

    // Restrict bounds so Bus Voltage (2000) falls back to 27.1 (1000).
    host.bounds.set({ start: 500, end: 1600 });
    fixture.detectChanges();
    expect(single.textContent).toContain('27.1 V');

    // Restrict bounds past all samples -> missing dash.
    host.bounds.set({ start: 5000, end: 6000 });
    fixture.detectChanges();
    expect(single.textContent).toContain('—');

    // Remove Cabin Temp source cleanly.
    host.sources.set([host.sources()[0]]);
    fixture.detectChanges();
    expect(flow.querySelectorAll('.autoflow__item').length).toBe(1);
    expect(grouped.querySelectorAll('.latest-set__group').length).toBe(1);
  });
});
