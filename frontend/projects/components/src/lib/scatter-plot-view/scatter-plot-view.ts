import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { PLOT_DEFAULT_COLORS } from '../plot-view/plot-model';

export interface ScatterPoint {
  readonly x: number | null;
  readonly y: number | null;
  readonly label?: string;
}

export interface ScatterSeries {
  readonly id: string;
  readonly name: string;
  readonly color?: string;
  readonly points: readonly ScatterPoint[];
}

const SVG_W = 600;
const SVG_H = 180;
const PAD_L = 48;
const PAD_R = 16;
const PAD_T = 16;
const PAD_B = 34;
const PLOT_W = SVG_W - PAD_L - PAD_R;
const PLOT_H = SVG_H - PAD_T - PAD_B;

/** Paired X/Y scatter plot with labelled axes and invalid sample reporting (L2-225). */
@Component({
  selector: 'tutti-scatter-plot-view',
  templateUrl: './scatter-plot-view.html',
  styleUrl: './scatter-plot-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ScatterPlotView {
  readonly title = input<string>('Scatter plot');
  readonly series = input.required<readonly ScatterSeries[]>();
  readonly xLabel = input<string>('X');
  readonly yLabel = input<string>('Y');

  protected readonly invalidCount = computed(() => {
    let bad = 0;
    for (const s of this.series()) {
      for (const p of s.points) {
        if (p.x === null || p.y === null || !Number.isFinite(p.x) || !Number.isFinite(p.y)) bad++;
      }
    }
    return bad;
  });

  protected readonly domain = computed(() => {
    let minX = Infinity;
    let maxX = -Infinity;
    let minY = Infinity;
    let maxY = -Infinity;
    for (const s of this.series()) {
      for (const p of s.points) {
        if (p.x === null || p.y === null || !Number.isFinite(p.x) || !Number.isFinite(p.y)) continue;
        if (p.x < minX) minX = p.x;
        if (p.x > maxX) maxX = p.x;
        if (p.y < minY) minY = p.y;
        if (p.y > maxY) maxY = p.y;
      }
    }
    if (!Number.isFinite(minX)) return { minX: 0, maxX: 1, minY: 0, maxY: 1, empty: true };
    if (minX === maxX) { minX -= 1; maxX += 1; }
    if (minY === maxY) { minY -= 1; maxY += 1; }
    return { minX, maxX, minY, maxY, empty: false };
  });

  protected readonly plotted = computed(() => {
    const d = this.domain();
    if (d.empty) return [];
    const spanX = Math.max(1e-9, d.maxX - d.minX);
    const spanY = Math.max(1e-9, d.maxY - d.minY);
    return this.series().map((s, idx) => {
      const color = s.color ?? PLOT_DEFAULT_COLORS[idx % PLOT_DEFAULT_COLORS.length];
      const dots = s.points
        .filter((p): p is { x: number; y: number; label?: string } =>
          p.x !== null && p.y !== null && Number.isFinite(p.x) && Number.isFinite(p.y),
        )
        .map((p) => ({
          cx: PAD_L + ((p.x - d.minX) / spanX) * PLOT_W,
          cy: PAD_T + PLOT_H - ((p.y - d.minY) / spanY) * PLOT_H,
          title: `${s.name}: (${p.x}, ${p.y})`,
        }));
      return { id: s.id, name: s.name, color, dots };
    });
  });
}
