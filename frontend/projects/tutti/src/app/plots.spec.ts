// Acceptance Test
// Traces to: L2-224 (AC1–AC4), L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  PlotView,
  StackedPlotView,
  type PlotLimitLine,
  type PlotSeries,
  type StackedPlotPane,
  type TimeBounds,
} from '@tutti/components';

@Component({
  imports: [PlotView, StackedPlotView],
  templateUrl: './plots.spec.host.html',
})
class Host {
  limits: readonly PlotLimitLine[] = [{ value: 30, label: 'High limit', tone: 'warning' }];
  series = signal<readonly PlotSeries[]>([
    {
      id: 'bus-a',
      name: 'Bus A',
      unit: 'V',
      color: 'var(--palette-signal-500)',
      points: [
        { timestamp: 1000, value: 28.0 },
        { timestamp: 2000, value: 28.4 },
        { timestamp: 3000, value: null }, // gap splits polyline into 2 segments
        { timestamp: 4000, value: 29.1 },
        { timestamp: 5000, value: 29.5 },
      ],
    },
  ]);
  paused = signal(false);
  cursor = signal<number | null>(null);
  bounds = signal<TimeBounds | null>(null);

  panes = signal<readonly StackedPlotPane[]>([
    {
      id: 'p1',
      title: 'Voltage',
      series: [{ id: 's1', name: 'V1', unit: 'V', points: [{ timestamp: 1000, value: 28 }, { timestamp: 5000, value: 29 }] }],
    },
    {
      id: 'p2',
      title: 'Current',
      series: [{ id: 's2', name: 'I1', unit: 'A', points: [{ timestamp: 1000, value: 4 }, { timestamp: 5000, value: 6 }] }],
    },
  ]);
  stackCursor = signal<number | null>(null);
  stackBounds = signal<TimeBounds | null>(null);
}

describe('PlotView, PlotLegend and StackedPlotView (@tutti/components)', () => {
  afterEach(() => document.body.replaceChildren());

  it('splits polylines across gaps, supports keyboard zoom/pan/pause/reset, live series add/remove and synchronized stacked cursors', () => {
    const fixture = TestBed.createComponent(Host);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    const host = fixture.componentInstance;

    const plot = root.querySelector('tutti-plot-view')!;
    // Gap splits bus-a into 2 polyline segments; limit line is drawn.
    expect(plot.querySelectorAll('polyline.plot-view__line').length).toBe(2);
    expect(plot.querySelectorAll('line.plot-view__limit').length).toBe(1);
    expect(plot.querySelector('tutti-plot-legend')!.textContent).toContain('Bus A');
    expect(plot.querySelector('tutti-plot-legend')!.textContent).toContain('29.5 V');

    // Keyboard '+' zooms in (narrowing viewBounds), '0' resets back to null.
    const svg = plot.querySelector<SVGElement>('svg.plot-view__svg')!;
    svg.dispatchEvent(new KeyboardEvent('keydown', { key: '+' }));
    fixture.detectChanges();
    expect(host.bounds()).not.toBeNull();
    expect(host.bounds()!.end - host.bounds()!.start).toBeLessThan(4000);

    svg.dispatchEvent(new KeyboardEvent('keydown', { key: '0' }));
    fixture.detectChanges();
    expect(host.bounds()).toBeNull();

    // Keyboard Space pauses; live series addition stays frozen until resumed.
    svg.dispatchEvent(new KeyboardEvent('keydown', { key: ' ' }));
    fixture.detectChanges();
    expect(host.paused()).toBe(true);
    host.series.set([
      ...host.series(),
      { id: 'bus-b', name: 'Bus B', unit: 'V', points: [{ timestamp: 1000, value: 27 }, { timestamp: 5000, value: 27.5 }] },
    ]);
    fixture.detectChanges();
    expect(plot.querySelector('tutti-plot-legend')!.textContent).not.toContain('Bus B');

    svg.dispatchEvent(new KeyboardEvent('keydown', { key: ' ' }));
    fixture.detectChanges();
    expect(host.paused()).toBe(false);
    expect(plot.querySelector('tutti-plot-legend')!.textContent).toContain('Bus B');

    // Stacked plots synchronize cursorTime and viewBounds across all panes.
    const stack = root.querySelector('tutti-stacked-plot-view')!;
    const paneSvgs = stack.querySelectorAll<SVGElement>('svg.plot-view__svg');
    expect(paneSvgs.length).toBe(2);
    host.stackCursor.set(3000);
    fixture.detectChanges();
    expect(stack.querySelectorAll('line.plot-view__cursor').length).toBe(2);

    paneSvgs[0].dispatchEvent(new KeyboardEvent('keydown', { key: '+' }));
    fixture.detectChanges();
    expect(host.stackBounds()).not.toBeNull();

    // Empty data renders readable empty state.
    host.series.set([]);
    fixture.detectChanges();
    expect(plot.textContent).toContain('No plot data in range');
  });
});
