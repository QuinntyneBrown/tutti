import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { Icon } from '../icon/icon';

/** A page number, or a gap where pages are left out. */
export type PaginationEntry = { readonly page: number } | { readonly gap: string };

/**
 * Numbered pagination for long tables (job history): `<nav aria-label="Pagination">`
 * with previous, the pages (current marked aria-current="page", long ranges
 * shortened to first, current ± 1 and last) and next. Ends are aria-disabled.
 * Under 576 px only previous, "Page 2 of 9" and next show. `page` is two-way.
 */
@Component({
  selector: 'tutti-pagination',
  templateUrl: './pagination.html',
  styleUrl: './pagination.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Pagination {
  /** The current page, from 1. */
  readonly page = model(1);
  readonly pageCount = input.required<number>();
  readonly label = input('Pagination');

  protected readonly atStart = computed(() => this.page() <= 1);
  protected readonly atEnd = computed(() => this.page() >= this.pageCount());

  protected readonly entries = computed<PaginationEntry[]>(() => {
    const count = this.pageCount();
    const current = this.page();
    const pages = new Set<number>();
    if (count <= 7) {
      for (let p = 1; p <= count; p++) pages.add(p);
    } else {
      for (const p of [1, current - 1, current, current + 1, count]) {
        if (p >= 1 && p <= count) pages.add(p);
      }
    }
    const sorted = [...pages].sort((a, b) => a - b);
    const entries: PaginationEntry[] = [];
    sorted.forEach((page, i) => {
      if (i > 0 && page - sorted[i - 1] > 1) entries.push({ gap: `gap-${page}` });
      entries.push({ page });
    });
    return entries;
  });

  protected go(page: number): void {
    if (page < 1 || page > this.pageCount() || page === this.page()) return;
    this.page.set(page);
  }

  protected isPage(entry: PaginationEntry): entry is { readonly page: number } {
    return 'page' in entry;
  }
}
