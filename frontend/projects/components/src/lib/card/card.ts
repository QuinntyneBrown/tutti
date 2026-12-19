import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
} from '@angular/core';

let nextId = 0;

/**
 * A bordered surface (1px line, 12px radius, no shadow) on a native element:
 * `<section tutti-card heading="Studio">`. The heading (an h3 by default)
 * names it; `[tuttiCardAside]` sits beside the heading (a badge), the body
 * follows, and `[tuttiCardFooter]` content goes in a ruled footer that hides
 * when empty. `well` makes it the 8px-radius bordered box instead.
 */
@Component({
  selector: '[tutti-card]',
  templateUrl: './card.html',
  styleUrl: './card.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class.card]': '!well()',
    '[class.card--interactive]': 'interactive()',
    '[class.card--selected]': 'selected()',
    '[class.card--flush]': 'flush()',
    '[class.well]': 'well()',
    '[attr.aria-labelledby]': 'heading() ? titleId : null',
  },
})
export class Card {
  readonly heading = input<string | null>(null);
  readonly headingLevel = input<2 | 3 | 4>(3);
  readonly interactive = input(false, { transform: booleanAttribute });
  readonly selected = input(false, { transform: booleanAttribute });
  readonly flush = input(false, { transform: booleanAttribute });
  readonly well = input(false, { transform: booleanAttribute });

  protected readonly titleId = `tutti-card-${nextId++}`;
  protected readonly level = computed(() => this.headingLevel());
}
