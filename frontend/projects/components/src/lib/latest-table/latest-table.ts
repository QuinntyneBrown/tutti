import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Badge } from '../badge/badge';
import { Table } from '../table/table';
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

/** Single latest-available-data table composed around unchanged Table (L2-223). */
@Component({
  selector: 'tutti-latest-table',
  imports: [Badge, Table],
  templateUrl: './latest-table.html',
  styleUrl: './latest-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LatestTable {
  readonly caption = input.required<string>();
  readonly sources = input.required<readonly LatestSource[]>();
  readonly samples = input<readonly LatestSample[]>([]);
  readonly bounds = input<TimeBounds | null>(null);

  protected readonly entries = computed(() =>
    reduceLatestEntries(this.sources(), this.samples(), this.bounds()),
  );
  protected readonly formatValue = formatLatestValue;
  protected readonly formatTime = formatLatestTime;
  protected readonly stateText = latestStateText;
  protected readonly stateTone = latestStateTone;
}
