import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  effect,
  input,
  model,
  signal,
} from '@angular/core';
import { Button } from '../button/button';
import { PlotLegend } from '../plot-legend/plot-legend';
import type { TimeBounds } from '../time-conductor/time-conductor';
import {
  PLOT_DEFAULT_COLORS,
  splitSeriesRuns,
  valueAtCursor,
  type PlotLegendEntry,
  type PlotLimitLine,
  type PlotSeries,
} from './plot-model';

const SVG_W = 600;
const SVG_H = 180;
const PAD_L = 48;
const PAD_R = 16;
const PAD_T = 16;
const PAD_B = 26;
const PLOT_W = SVG_W - PAD_L - PAD_R;
const PLOT_H = SVG_H - PAD_T - PAD_B;

/**
 * Single or overlaid telemetry plot (L2-224): SVG grid, axes, limits, gap-aware segmented
 * polylines, interactive cursor readout, pan, zoom, pause/resume, reset and PlotLegend.
 */
@Component({
  selector: 'tutti-plot-view',
  imports: [Button, PlotLegend],
  templateUrl: './plot-view.html',
  styleUrl: './plot-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlotView {
  readonly title = input<string>('Telemetry plot');
  readonly series = input.required<readonly PlotSeries[]>();
  readonly limits = input<readonly PlotLimitLine[]>([]);
  readonly showGrid = input(true, { transform: booleanAttribute });
  readonly showLegend = input(true, { transform: booleanAttribute });

  readonly paused = model<boolean>(false);
  readonly cursorTime = model<number | null>(null);
  readonly viewBounds = model<TimeBounds | null>(null);

  private readonly snapshot = signal<readonly PlotSeries[]>([]);
  private readonly hiddenIds = signal<ReadonlySet<string>>(new Set());

  constructor() {
    effect(() => {
      const live = this.series();
      if (!this.paused()) {
        this.snapshot.set(live);
      }
    });
  }

  protected readonly activeSeries = computed(() =>
    this.paused() ? this.snapshot() : this.series(),
  );

  protected readonly dataBounds = computed<TimeBounds>(() => {
    let minT = Infinity;
    let maxT = -Infinity;
    for (const s of this.activeSeries()) {
      for (const p of s.points) {
        if (p.timestamp < minT) minT = p.timestamp;
        if (p.timestamp > maxT) maxT = p.timestamp;
      }
    }
    if (!Number.isFinite(minT) || !Number.isFinite(maxT)) return { start: 0, end: 1000 };
    if (minT === maxT) return { start: minT - 500, end: maxT + 500 };
    return { start: minT, end: maxT };
  });

  protected readonly effectiveBounds = computed<TimeBounds>(() => this.viewBounds() ?? this.dataBounds());

  protected readonly yDomain = computed(() => {
    const b = this.effectiveBounds();
    const hidden = this.hiddenIds();
    let minY = Infinity;
    let maxY = -Infinity;
    for (const s of this.activeSeries()) {
      if (s.visible === false || hidden.has(s.id)) continue;
      for (const p of s.points) {
        if (p.timestamp < b.start || p.timestamp > b.end) continue;
        if (p.value !== null && Number.isFinite(p.value)) {
          if (p.value < minY) minY = p.value;
          if (p.value > maxY) maxY = p.value;
        }
      }
    }
    for (const lim of this.limits()) {
      if (lim.value < minY) minY = lim.value;
      if (lim.value > maxY) maxY = lim.value;
    }
    if (!Number.isFinite(minY) || !Number.isFinite(maxY)) return { min: 0, max: 100 };
    if (minY === maxY) return { min: minY - 1, max: maxY + 1 };
    const pad = (maxY - minY) * 0.08;
    return { min: minY - pad, max: maxY + pad };
  });

  protected readonly hasData = computed(() =>
    this.activeSeries().some((s) => s.points.some((p) => p.value !== null && Number.isFinite(p.value))),
  );

  protected readonly gridLines = [0, 0.25, 0.5, 0.75, 1].map((f) => PAD_T + f * PLOT_H);

  protected readonly renderedLimits = computed(() => {
    const y = this.yDomain();
    return this.limits().map((l) => ({
      ...l,
      y: mapY(l.value, y.min, y.max),
    }));
  });

  protected readonly renderedSeries = computed(() => {
    const b = this.effectiveBounds();
    const y = this.yDomain();
    const hidden = this.hiddenIds();
    return this.activeSeries().map((s, idx) => {
      const color = s.color ?? PLOT_DEFAULT_COLORS[idx % PLOT_DEFAULT_COLORS.length];
      const visible = s.visible !== false && !hidden.has(s.id);
      if (!visible) return { id: s.id, color, segments: [] as string[], markers: [] as { x: number; y: number }[], showLines: s.showLines !== false, showMarkers: !!s.showMarkers };
      const inRange = s.points.filter((p) => p.timestamp >= b.start && p.timestamp <= b.end);
      const runs = splitSeriesRuns(inRange);
      const segments = runs.map((run) => {
        const coords: string[] = [];
        for (let i = 0; i < run.length; i++) {
          const px = mapX(run[i].timestamp, b.start, b.end);
          const py = mapY(run[i].value, y.min, y.max);
          if (s.interpolation === 'step' && i > 0) {
            const prevY = mapY(run[i - 1].value, y.min, y.max);
            coords.push(`${px.toFixed(1)},${prevY.toFixed(1)}`);
          }
          coords.push(`${px.toFixed(1)},${py.toFixed(1)}`);
        }
        return coords.join(' ');
      });
      const markers = runs.flat().map((pt) => ({
        x: mapX(pt.timestamp, b.start, b.end),
        y: mapY(pt.value, y.min, y.max),
      }));
      return { id: s.id, color, segments, markers, showLines: s.showLines !== false, showMarkers: !!s.showMarkers };
    });
  });

  protected readonly cursorX = computed<number | null>(() => {
    const c = this.cursorTime();
    if (c === null) return null;
    const b = this.effectiveBounds();
    if (c < b.start || c > b.end) return null;
    return mapX(c, b.start, b.end);
  });

  protected readonly legendEntries = computed<PlotLegendEntry[]>(() => {
    const hidden = this.hiddenIds();
    const c = this.cursorTime();
    return this.activeSeries().map((s, idx) => ({
      id: s.id,
      name: s.name,
      unit: s.unit,
      color: s.color ?? PLOT_DEFAULT_COLORS[idx % PLOT_DEFAULT_COLORS.length],
      value: valueAtCursor(s.points, c),
      visible: s.visible !== false && !hidden.has(s.id),
    }));
  });

  protected readonly xStartLabel = computed(() => formatUtc(this.effectiveBounds().start));
  protected readonly xEndLabel = computed(() => formatUtc(this.effectiveBounds().end));
  protected readonly yMaxLabel = computed(() => formatNum(this.yDomain().max));
  protected readonly yMinLabel = computed(() => formatNum(this.yDomain().min));

  protected togglePause(): void {
    const next = !this.paused();
    if (next) this.snapshot.set(this.series());
    this.paused.set(next);
  }

  protected toggleSeries(id: string): void {
    this.hiddenIds.update((set) => {
      const next = new Set(set);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  protected zoom(factor: number): void {
    const b = this.effectiveBounds();
    const span = Math.max(10, (b.end - b.start) * factor);
    const mid = (b.start + b.end) / 2;
    this.viewBounds.set({ start: Math.round(mid - span / 2), end: Math.round(mid + span / 2) });
  }

  protected pan(fraction: number): void {
    const b = this.effectiveBounds();
    const shift = Math.round((b.end - b.start) * fraction);
    this.viewBounds.set({ start: b.start + shift, end: b.end + shift });
  }

  protected reset(): void {
    this.viewBounds.set(null);
    this.cursorTime.set(null);
  }

  protected onPointerMove(event: MouseEvent): void {
    const svg = event.currentTarget as SVGSVGElement;
    const rect = svg.getBoundingClientRect();
    if (rect.width <= 0) return;
    const svgX = ((event.clientX - rect.left) / rect.width) * SVG_W;
    const clamped = Math.max(PAD_L, Math.min(SVG_W - PAD_R, svgX));
    const ratio = (clamped - PAD_L) / PLOT_W;
    const b = this.effectiveBounds();
    this.cursorTime.set(Math.round(b.start + ratio * (b.end - b.start)));
  }

  protected onPointerLeave(): void {
    this.cursorTime.set(null);
  }

  protected onKeydown(event: KeyboardEvent): void {
    switch (event.key) {
      case '+':
      case '=':
        event.preventDefault();
        this.zoom(0.5);
        break;
      case '-':
        event.preventDefault();
        this.zoom(2);
        break;
      case 'ArrowLeft':
        event.preventDefault();
        this.pan(-0.2);
        break;
      case 'ArrowRight':
        event.preventDefault();
        this.pan(0.2);
        break;
      case '0':
        event.preventDefault();
        this.reset();
        break;
      case ' ':
        event.preventDefault();
        this.togglePause();
        break;
    }
  }
}

function mapX(t: number, start: number, end: number): number {
  const span = Math.max(1, end - start);
  return PAD_L + ((t - start) / span) * PLOT_W;
}

function mapY(v: number, min: number, max: number): number {
  const span = Math.max(1e-9, max - min);
  return PAD_T + PLOT_H - ((v - min) / span) * PLOT_H;
}

function formatUtc(ms: number): string {
  return new Date(ms).toISOString().slice(11, 19) + 'Z';
}

function formatNum(n: number): string {
  return Number.isInteger(n) ? String(n) : n.toFixed(1);
}
