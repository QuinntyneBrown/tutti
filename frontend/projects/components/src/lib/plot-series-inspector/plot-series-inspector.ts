import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { Button } from '../button/button';
import { Checkbox } from '../checkbox/checkbox';
import { FormField } from '../form-field/form-field';
import { Select, type SelectOption } from '../select/select';
import { SwatchPicker, TUTTI_PALETTE_SWATCHES } from '../swatch-picker/swatch-picker';
import type { PlotSeries } from '../plot-view/plot-model';

export interface PlotDisplayConfig {
  readonly series: readonly PlotSeries[];
  readonly showGrid: boolean;
  readonly showLimits: boolean;
  readonly showLegend: boolean;
  readonly axes: readonly string[];
}

/**
 * Inspector panel for configuring plot series colours, lines, markers, interpolation,
 * axis assignment, grid, limits and legend visibility, with baseline restore (L2-225).
 */
@Component({
  selector: 'tutti-plot-series-inspector',
  imports: [Button, Checkbox, FormField, Select, SwatchPicker],
  templateUrl: './plot-series-inspector.html',
  styleUrl: './plot-series-inspector.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlotSeriesInspector {
  readonly config = model.required<PlotDisplayConfig>();
  readonly baseline = input<PlotDisplayConfig | null>(null);

  protected readonly palette = TUTTI_PALETTE_SWATCHES;
  protected readonly interpolationOptions: readonly SelectOption[] = [
    { value: 'linear', label: 'Linear' },
    { value: 'step', label: 'Step' },
  ];

  protected readonly axisOptions = computed<readonly SelectOption[]>(() =>
    this.config().axes.map((a) => ({ value: a, label: a })),
  );

  protected swatchIdOf(color?: string): string | null {
    return this.palette.find((s) => s.color === color)?.id ?? null;
  }

  protected updateDisplay(patch: Partial<Pick<PlotDisplayConfig, 'showGrid' | 'showLimits' | 'showLegend'>>): void {
    this.config.update((c) => ({ ...c, ...patch }));
  }

  protected updateSeries(id: string, patch: Partial<PlotSeries>): void {
    this.config.update((c) => ({
      ...c,
      series: c.series.map((s) => (s.id === id ? { ...s, ...patch } : s)),
    }));
  }

  protected setSeriesColor(id: string, swatchId: string | null): void {
    const color = this.palette.find((p) => p.id === swatchId)?.color;
    if (color) this.updateSeries(id, { color });
  }

  protected restore(): void {
    const base = this.baseline();
    if (!base) return;
    this.config.set({
      ...base,
      axes: [...base.axes],
      series: base.series.map((s) => ({ ...s, points: [...s.points] })),
    });
  }
}
