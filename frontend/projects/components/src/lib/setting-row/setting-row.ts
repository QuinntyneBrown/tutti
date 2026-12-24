import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  input,
  model,
  output,
} from '@angular/core';
import { Switch } from '../switch/switch';

/**
 * Setting row (Magic Patterns "Accept jobs from Studio"): a title and help in a
 * bordered surface box, with a switch named by the title. `manual` passes
 * through to the switch, so turning it on can ask for consent first (L2-049).
 */
@Component({
  selector: 'tutti-setting-row',
  templateUrl: './setting-row.html',
  styleUrl: './setting-row.scss',
  imports: [Switch],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'setting-row' },
})
export class SettingRow {
  readonly title = input.required<string>();
  /** Accessible name for the switch when it needs more context than the visible title (L2-263 AC6). */
  readonly ariaLabel = input('');
  readonly help = input('');
  readonly checked = model(false);
  readonly manual = input(false, { transform: booleanAttribute });
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly toggleRequest = output<boolean>();
}
