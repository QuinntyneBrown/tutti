import { ChangeDetectionStrategy, Component, booleanAttribute, computed, input } from '@angular/core';

export type BadgeTone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';

/**
 * A small toned label: 20px, 4px radius, 11px medium text on the raised ground,
 * toned only in its text. The word carries the meaning, not the colour.
 * `<tutti-badge tone="success">online</tutti-badge>`
 */
@Component({
  selector: 'tutti-badge',
  templateUrl: './badge.html',
  styleUrl: './badge.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'classes()' },
})
export class Badge {
  readonly tone = input<BadgeTone>('neutral');
  /** A number: centred, mono and tabular, at least as wide as it is tall. */
  readonly count = input(false, { transform: booleanAttribute });

  protected readonly classes = computed(() => {
    const tone = this.tone() === 'neutral' ? '' : ` badge--${this.tone()}`;
    return `badge${tone}${this.count() ? ' badge--count' : ''}`;
  });
}
