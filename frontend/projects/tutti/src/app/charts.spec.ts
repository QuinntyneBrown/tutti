// Acceptance Test
// Traces to: L2-225 (AC1–AC3), L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  BarGraphView,
  PlotSeriesInspector,
  PlotView,
  ScatterPlotView,
  type BarDatum,
  type PlotDisplayConfig,
  type ScatterSeries,
} from '@tutti/components';

const BASELINE: PlotDisplayConfig = {
  series: [
    {
      id: 's1',
      name: 'Bus A',
      unit: 'V',
      color: 'var(--palette-signal-500)',
      interpolation: 'linear',
      showLines: true,
      showMarkers: false,
      yAxisId: 'primary',
      points: [
        { timestamp: 1000, value: 28 },
        { timestamp: 2000, value: 29 },
      ],
    },
  ],
  showGrid: true,
  showLimits: true,
  showLegend: true,
  axes: ['primary', 'secondary'],
};

@Component({
  imports: [BarGraphView, ScatterPlotView, PlotView, PlotSeriesInspector],
  templateUrl: './charts.spec.host.html',
})
class Host {
  bars = signal<readonly BarDatum[]>([
    { id: 'a', label: 'Ada', value: 12, unit: 'jobs' },
    { id: 'b', label: 'Kofi', value: null, unit: 'jobs' },
    { id: 'c', label: 'Mira', value: Number.NaN, unit: 'jobs' },
  ]);
  scatter = signal<readonly ScatterSeries[]>([
    {
      id: 'lat',
      name: 'Peers',
      points: [
        { x: 20, y: 3 },
        { x: 80, y: 11 },
        { x: null, y: 5 },
      ],
    },
  ]);
  baseline = BASELINE;
  config = signal<PlotDisplayConfig>(structuredClone(BASELINE));
}

describe('BarGraphView, ScatterPlotView and PlotSeriesInspector (@tutti/components)', () => {
  afterEach(() => document.body.replaceChildren());

  it('renders bar and scatter charts with missing sample notices, edits series/axis options and restores baseline', () => {
    const fixture = TestBed.createComponent(Host);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    const host = fixture.componentInstance;

    const bar = root.querySelector('tutti-bar-graph-view')!;
    expect(bar.querySelectorAll('rect.chart-card__bar').length).toBe(1);
    expect(bar.textContent).toContain('Ada');
    expect(bar.textContent).toContain('2 missing or invalid');

    const scatter = root.querySelector('tutti-scatter-plot-view')!;
    expect(scatter.querySelectorAll('circle.chart-card__point').length).toBe(2);
    expect(scatter.textContent).toContain('1 invalid');

    // Inspector edits colour, markers, interpolation, axis assignment and restores baseline.
    const inspector = root.querySelector('tutti-plot-series-inspector')!;
    const amberRadio = inspector.querySelector<HTMLButtonElement>('[role="radio"][aria-label="Amber"]')!;
    amberRadio.click();
    fixture.detectChanges();
    expect(host.config().series[0].color).toBe('var(--palette-amber-300)');

    const selects = [...inspector.querySelectorAll<HTMLSelectElement>('select')];
    const interpSelect = selects.find((s) => [...s.options].some((o) => o.value === 'step'))!;
    interpSelect.value = 'step';
    interpSelect.dispatchEvent(new Event('change'));
    const axisSelect = selects.find((s) => [...s.options].some((o) => o.value === 'secondary'))!;
    axisSelect.value = 'secondary';
    axisSelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    expect(host.config().series[0].interpolation).toBe('step');
    expect(host.config().series[0].yAxisId).toBe('secondary');

    // Restore defaults brings back primary axis, linear interpolation and Signal colour.
    const restoreBtn = [...inspector.querySelectorAll<HTMLButtonElement>('button')].find((b) =>
      b.textContent?.includes('Restore'),
    )!;
    restoreBtn.click();
    fixture.detectChanges();
    expect(host.config().series[0].yAxisId).toBe('primary');
    expect(host.config().series[0].interpolation).toBe('linear');
    expect(host.config().series[0].color).toBe('var(--palette-signal-500)');
  });
});
