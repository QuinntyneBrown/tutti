import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { PlotView } from '../plot-view/plot-view';
import type { StackedPlotPane } from '../plot-view/plot-model';
import type { TimeBounds } from '../time-conductor/time-conductor';

/** Vertical stack of PlotView panes sharing one synchronized cursor and time axis (L2-224). */
@Component({
  selector: 'tutti-stacked-plot-view',
  imports: [PlotView],
  templateUrl: './stacked-plot-view.html',
  styleUrl: './stacked-plot-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StackedPlotView {
  readonly panes = input.required<readonly StackedPlotPane[]>();
  readonly cursorTime = model<number | null>(null);
  readonly viewBounds = model<TimeBounds | null>(null);
  readonly paused = model<boolean>(false);
}
