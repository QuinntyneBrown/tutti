import { ChangeDetectionStrategy, Component, ViewEncapsulation, booleanAttribute, input } from '@angular/core';

/**
 * Facts (Magic Patterns Fact) on a native `<dl>`: the term in subtle on the left (7.5rem, or
 * 6rem when `narrow`), the value on the right. Holds `<div tutti-fact>` pairs. Values may hold
 * `.facts__aside` (subtle) and `.facts__ok` (ok green) spans, so the styles are not encapsulated
 * and are scoped to the `facts` block.
 */
@Component({
  selector: 'dl[tutti-description-list]',
  templateUrl: './description-list.html',
  styleUrl: './description-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  host: {
    class: 'facts',
    '[class.facts--narrow]': 'narrow()',
  },
})
export class DescriptionList {
  readonly narrow = input(false, { transform: booleanAttribute });
}
