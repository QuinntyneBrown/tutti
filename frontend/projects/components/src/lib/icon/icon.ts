import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ICONS, type IconName } from './icons/registry';
import type { IconShape } from './icons/shape';

export type { IconName } from './icons/registry';

/**
 * A Lucide icon (ISC licence) drawn with currentColor, so it takes the text
 * colour of its control. Icons live in ./icons, one file per component group.
 */
@Component({
  selector: 'tutti-icon',
  templateUrl: './icon.html',
  styleUrl: './icon.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Icon {
  readonly name = input.required<IconName>();
  protected readonly shapes = computed<readonly IconShape[]>(() => ICONS[this.name()]);
}
