import { ChangeDetectionStrategy, Component, ViewEncapsulation, input } from '@angular/core';

/**
 * A quiet table in the Magic Patterns style: 12px medium subtle heads, 14px cells, 1px lines
 * between rows, the surface ground on hover and on rows with aria-selected="true". The wrapper
 * scrolls sideways on narrow screens. Project `<thead>` and `<tbody>`; mark numeric cells `.num`.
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
  host: { class: 'table-wrap' },
})
export class Table {
  /** Names the table for assistive tech; visually hidden. */
  readonly caption = input.required<string>();
}
