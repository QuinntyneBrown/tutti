import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Badge } from '../badge/badge';
import type { TimeBounds } from '../time-conductor/time-conductor';
import {
  formatLatestTime,
  formatLatestValue,
  latestStateText,
  latestStateTone,
  reduceLatestEntries,
  type LatestSample,
  type LatestSource,
} from '../latest-values/latest-values';

/** Responsive flowing-column view of latest source values (L2-223). */
@Component({
  selector: 'tutti-autoflow-view',
  imports: [Badge],
  templateUrl: './autoflow-view.html',
  styleUrl: './autoflow-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AutoflowView {
  readonly sources = input.required<readonly LatestSource[]>();
  readonly samples = input<readonly LatestSample[]>([]);
  readonly bounds = input<TimeBounds | null>(null);
  readonly columnWidth = input<string>('13rem');

  protected readonly entries = computed(() =>
    reduceLatestEntries(this.sources(), this.samples(), this.bounds()),
  );
  protected readonly formatValue = formatLatestValue;
  protected readonly formatTime = formatLatestTime;
  protected readonly stateText = latestStateText;
  protected readonly stateTone = latestStateTone;
}
