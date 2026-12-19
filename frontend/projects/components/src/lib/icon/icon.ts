import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * The icons the Magic Patterns screens use, from Lucide (ISC licence), drawn
 * with currentColor so they take the text colour of their control.
 */
export type IconName = 'plus' | 'settings' | 'sun' | 'moon' | 'wifi' | 'wifi-off' | 'loader';

@Component({
  selector: 'tutti-icon',
  templateUrl: './icon.html',
  styleUrl: './icon.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Icon {
  readonly name = input.required<IconName>();
}
