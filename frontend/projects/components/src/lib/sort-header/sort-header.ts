import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { Icon } from '../icon/icon';

export type SortDirection = 'asc' | 'desc';
export interface Sort {
  readonly key: string;
  readonly direction: SortDirection;
}

/**
 * A column head that sorts its table: `<th tutti-sort-header key="jobs" first="desc" [(sort)]="sort">Jobs</th>`.
 * The button inside sorts by this column, `first` way round, and reverses it when chosen again. Only the sorted
 * column has an arrow and aria-sort (APG sortable table).
 */
@Component({
  selector: 'th[tutti-sort-header]',
  templateUrl: './sort-header.html',
  styleUrl: './sort-header.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { scope: 'col', '[attr.aria-sort]': 'ariaSort()' },
})
export class SortHeader {
  readonly key = input.required<string>();
  readonly sort = model.required<Sort>();
  /** The direction of the first click: largest or newest first suits numbers and dates. */
  readonly first = input<SortDirection>('asc');

  protected readonly direction = computed(() =>
    this.sort().key === this.key() ? this.sort().direction : null,
  );
  protected readonly ariaSort = computed(() => {
    const direction = this.direction();
    return direction && (direction === 'asc' ? 'ascending' : 'descending');
  });

  protected choose(): void {
    const now = this.direction();
    this.sort.set({ key: this.key(), direction: now ? (now === 'asc' ? 'desc' : 'asc') : this.first() });
  }
}
