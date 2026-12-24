import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
  output,
} from '@angular/core';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';
import { Lockup } from '../lockup/lockup';
import { FullScreenToggle } from '../full-screen-toggle/full-screen-toggle';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/**
 * The top bar (MP Factory header): the lockup linked home, a divider, the
 * factory name (the page's h1) with its Wi-Fi network, then the actions.
 * The sync pill comes in through `[tuttiTopBarStatus]` and any further
 * actions through the default slot; Clients & network, Settings, the theme
 * toggle and New job follow. With no factory name (and not loading) it is the welcome bar:
 * lockup and theme toggle only.
 */
@Component({
  selector: 'tutti-top-bar',
  templateUrl: './top-bar.html',
  styleUrl: './top-bar.scss',
  imports: [Lockup, Icon, IconButton, Button, FullScreenToggle, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopBar {
  readonly brandHref = input('/');
  readonly brandLabel = input('Tutti home');
  readonly factoryName = input<string | null>(null);
  /** The Wi-Fi network's name as the OS reports it. */
  readonly network = input<string | null>(null);
  /** No network: shows "No network" with a warning Wi-Fi icon. */
  readonly isolated = input(false, { transform: booleanAttribute });
  /** The factory name is still loading: a skeleton stands in for it. */
  readonly loading = input(false, { transform: booleanAttribute });
  /** Show **Clients & network**, which opens the Settings page (L2-059). */
  readonly clients = input(false, { transform: booleanAttribute });
  /** Show the Settings icon button. */
  readonly settings = input(false, { transform: booleanAttribute });
  readonly settingsLabel = input('Settings for this computer');
  readonly themeToggle = input(true, { transform: booleanAttribute });
  /** Show the New job button. */
  readonly newJob = input(false, { transform: booleanAttribute });
  readonly newJobLabel = input('New job');

  readonly clientsClick = output<void>();
  readonly settingsClick = output<void>();
  readonly newJobClick = output<void>();

  protected readonly hasFactory = computed(() => this.factoryName() !== null || this.loading());
  protected readonly networkText = computed(() =>
    this.isolated() ? 'No network' : this.network(),
  );
}
