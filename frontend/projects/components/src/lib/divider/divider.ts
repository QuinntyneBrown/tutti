import { ChangeDetectionStrategy, Component, booleanAttribute, computed, input } from '@angular/core';

export type DividerOrientation = 'horizontal' | 'vertical';

/**
 * A 1px rule between unrelated groups in one surface: horizontal with 24px above
 * and below, or vertical between controls (the top bar's factory-name rule).
 * A separator to assistive technology unless marked decorative.
 */
@Component({
  selector: 'tutti-divider',
  templateUrl: './divider.html',
  styleUrl: './divider.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.role]': 'decorative() ? "presentation" : "separator"',
    '[attr.aria-orientation]': 'decorative() ? null : orientation()',
    '[attr.aria-hidden]': 'decorative() ? "true" : null',
  },
})
export class Divider {
  readonly orientation = input<DividerOrientation>('horizontal');
  readonly decorative = input(false, { transform: booleanAttribute });

  protected readonly classes = computed(() => `divider divider--${this.orientation()}`);
}
