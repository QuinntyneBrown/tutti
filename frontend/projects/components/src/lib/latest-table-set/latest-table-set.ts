import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { LatestTable } from '../latest-table/latest-table';
import type { LatestSample, LatestSource } from '../latest-values/latest-values';
import type { TimeBounds } from '../time-conductor/time-conductor';

/** Grouped latest-available-data tables (L2-223). */
@Component({
  selector: 'tutti-latest-table-set',
  imports: [LatestTable],
  templateUrl: './latest-table-set.html',
  styleUrl: './latest-table-set.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LatestTableSet {
  readonly sources = input.required<readonly LatestSource[]>();
  readonly samples = input<readonly LatestSample[]>([]);
  readonly bounds = input<TimeBounds | null>(null);

  protected readonly groups = computed(() => {
    const map = new Map<string, LatestSource[]>();
    for (const s of this.sources()) {
      const key = s.group?.trim() || 'General';
      const list = map.get(key) ?? [];
      list.push(s);
      map.set(key, list);
    }
    return [...map.entries()].map(([name, sources]) => ({ name, sources }));
  });
}
