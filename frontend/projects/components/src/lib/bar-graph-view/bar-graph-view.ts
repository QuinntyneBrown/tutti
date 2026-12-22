import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { PLOT_DEFAULT_COLORS } from '../plot-view/plot-model';

export interface BarDatum {
  readonly id: string;
  readonly label: string;
  readonly value: number | null;
  readonly color?: string;
  readonly unit?: string;
}

const SVG_W = 600;
const SVG_H = 180;
const PAD_L = 48;
const PAD_R = 16;
const PAD_T = 16;
const PAD_B = 34;
const PLOT_W = SVG_W - PAD_L - PAD_R;
const PLOT_H = SVG_H - PAD_T - PAD_B;

/** Categorical bar graph with labelled axes and missing/invalid sample notices (L2-225). */
@Component({
  selector: 'tutti-bar-graph-view',
  templateUrl: './bar-graph-view.html',
  styleUrl: './bar-graph-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarGraphView {
  readonly title = input<string>('Bar chart');
  readonly data = input.required<readonly BarDatum[]>();
  readonly xLabel = input<string>('');
  readonly yLabel = input<string>('');

  protected readonly missingCount = computed(() =>
    this.data().filter((d) => d.value === null || !Number.isFinite(d.value)).length,
  );

  protected readonly maxVal = computed(() => {
    let max = 0;
    for (const d of this.data()) {
      if (d.value !== null && Number.isFinite(d.value) && d.value > max) max = d.value;
    }
    return max > 0 ? max : 1;
  });

  protected readonly bars = computed(() => {
    const list = this.data();
    if (!list.length) return [];
    const max = this.maxVal();
    const slotW = PLOT_W / list.length;
    const barW = Math.max(8, Math.min(64, slotW * 0.65));
    return list.map((d, i) => {
      const valid = d.value !== null && Number.isFinite(d.value);
      const val = valid ? (d.value as number) : 0;
      const height = valid ? Math.max(2, (Math.max(0, val) / max) * PLOT_H) : 0;
      const x = PAD_L + i * slotW + (slotW - barW) / 2;
      const y = PAD_T + PLOT_H - height;
      return {
        id: d.id,
        label: d.label,
        valid,
        valueText: valid ? (d.unit ? `${val} ${d.unit}` : String(val)) : '—',
        color: d.color ?? PLOT_DEFAULT_COLORS[i % PLOT_DEFAULT_COLORS.length],
        x,
        y,
        width: barW,
        height,
        centerX: x + barW / 2,
      };
    });
  });
}
