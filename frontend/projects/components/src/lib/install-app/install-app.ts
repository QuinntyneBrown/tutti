import { ChangeDetectionStrategy, Component, booleanAttribute, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';

/** The Install Tutti row under About in Settings: a help line and a button, busy while the browser asks. */
@Component({
  selector: 'tutti-install-app',
  imports: [Button, Icon],
  templateUrl: './install-app.html',
  styleUrl: './install-app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'install-app' },
})
export class InstallApp {
  readonly busy = input(false, { transform: booleanAttribute });
  readonly install = output<void>();
}
