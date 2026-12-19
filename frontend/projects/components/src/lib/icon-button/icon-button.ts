import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type IconButtonSize = 'sm' | 'md';

/**
 * An icon-only button on a native <button> (design system .btn--icon): 36×36,
 * or 32×32 small. The required label is its accessible name and tooltip:
 * `<button tutti-icon-button label="Settings for this computer">`.
 */
@Component({
  selector: 'button[tutti-icon-button]',
  templateUrl: './icon-button.html',
  styleUrl: './icon-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.type]': 'type()',
    '[attr.aria-label]': 'label()',
    '[attr.title]': 'label()',
  },
})
export class IconButton {
  readonly label = input.required<string>();
  readonly type = input<'button' | 'submit' | 'reset'>('button');
  readonly size = input<IconButtonSize>('md');

  protected readonly classes = computed(() => `icon-button icon-button--${this.size()}`);
}
