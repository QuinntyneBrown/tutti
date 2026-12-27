import { ChangeDetectionStrategy, Component, booleanAttribute, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Icon, type IconName } from '../icon/icon';
import { Switch } from '../switch/switch';

/**
 * One row of an access list (Magic Patterns Settings Network, L2-076): an icon, a heading, what it means now (the
 * projected text), a polite status line, and on the right either On or Off with a switch, or a fixed `answer` such as
 * "Refused" on the surface ground. The switch is manual: it asks with `toggleRequest`, and `on` changes only when
 * the caller says so. While `busy` it is dimmed and ignores presses, keeps focus, and the status shows `progress`;
 * after that it shows `saved` until it is cleared. With an `action` such as "Remove" (L2-304) the row has that button
 * in place of the switch.
 */
@Component({
  selector: 'li[tutti-access-item]',
  templateUrl: './access-item.html',
  styleUrl: './access-item.scss',
  imports: [Button, Icon, Switch],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'access-list__item', '[class.access-list__item--fixed]': '!!answer()' },
})
export class AccessItem {
  readonly icon = input.required<IconName>();
  readonly heading = input.required<string>();
  /** A fixed answer in place of a switch, such as "Refused". */
  readonly answer = input('');
  /** A button in place of a switch, such as "Remove". Its accessible name adds the heading. */
  readonly action = input('');
  readonly actionClick = output<void>();
  /** The switch's accessible name, such as "Home-network access". */
  readonly switchLabel = input('');
  readonly on = input(false, { transform: booleanAttribute });
  readonly busy = input(false, { transform: booleanAttribute });
  /** Shown with a spinner while busy: "Turning on…". */
  readonly progress = input('');
  /** Shown with a check when not busy: "Saved. Home-network access is on." */
  readonly saved = input('');
  readonly toggleRequest = output<boolean>();

  protected request(wanted: boolean): void {
    if (!this.busy()) this.toggleRequest.emit(wanted);
  }
}
