import { ChangeDetectionStrategy, Component, ViewEncapsulation, booleanAttribute, input } from '@angular/core';

/**
 * A quiet table in the Magic Patterns style: 12px medium subtle heads, 14px cells, 1px lines
 * between rows, the surface ground on hover and on rows with aria-selected="true". The wrapper
 * scrolls sideways on narrow screens. Project `<thead>` and `<tbody>`; mark numeric cells `.num`.
 * `flush` drops the box for a table that sits straight on the page, ruled above and below its head
 * and under each row (MP Clients); `stack` makes each row a block under 768 px, with the `table__main`
 * cell first and the `table__end` cell in the corner; `fixed` gives the columns the widths their heads set.
 *
 * Styles reach the projected rows, so the component is not encapsulated; every rule is scoped
 * to the `table` and `table-wrap` blocks.
 */
@Component({
  selector: 'tutti-table',
  templateUrl: './table.html',
  styleUrl: './table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  host: { class: 'table-wrap', '[class.table-wrap--flush]': 'flush()', '[class.table-wrap--stack]': 'stack()' },
})
export class Table {
  /** Names the table for assistive tech; visually hidden. */
  readonly caption = input.required<string>();
  readonly flush = input(false, { transform: booleanAttribute });
  readonly stack = input(false, { transform: booleanAttribute });
  readonly fixed = input(false, { transform: booleanAttribute });
}
