import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import type { PlotLegendEntry } from '../plot-view/plot-model';

/** Interactive legend displaying series colour swatch, name, value readout and visibility toggle (L2-224). */
@Component({
  selector: 'tutti-plot-legend',
  templateUrl: './plot-legend.html',
  styleUrl: './plot-legend.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlotLegend {
  readonly entries = input.required<readonly PlotLegendEntry[]>();
  readonly toggleSeries = output<string>();

  protected format(entry: PlotLegendEntry): string {
    if (entry.value === null || !Number.isFinite(entry.value)) return '—';
    const num = Number.isInteger(entry.value) ? String(entry.value) : entry.value.toFixed(2).replace(/\.?0+$/, '');
    return entry.unit ? `${num} ${entry.unit}` : num;
  }
}
