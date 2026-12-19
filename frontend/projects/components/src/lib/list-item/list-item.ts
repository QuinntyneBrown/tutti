import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';

/**
 * One row of a `tutti-list`: an optional lead (`[tuttiListLead]`, such as an avatar), the title
 * and meta, and an optional trail (`[tuttiListTrail]`, such as a badge). Put it on the `<li>`, or
 * for an interactive row on the `<a>` or `<button>` inside the `<li>`. Truncated meta keeps its
 * full text in `title`. Styled by `tutti-list`.
 */
@Component({
  selector: '[tutti-list-item]',
  templateUrl: './list-item.html',
  styleUrl: './list-item.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'list__item',
    '[class.list__item--interactive]': 'interactive()',
  },
})
export class ListItem {
  /** The row's name. */
  readonly label = input.required<string>();
  /** Facts joined with " · ". */
  readonly meta = input<string>();
  readonly interactive = input(false, { transform: booleanAttribute });
}
