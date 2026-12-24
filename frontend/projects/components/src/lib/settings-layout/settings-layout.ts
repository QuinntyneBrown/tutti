import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon, type IconName } from '../icon/icon';
import { Lockup } from '../lockup/lockup';
import { FullScreenToggle } from '../full-screen-toggle/full-screen-toggle';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/** One section of the Settings page, such as Clients or Network. */
export interface SettingsSectionLink {
  readonly id: string;
  readonly label: string;
  /** One line under the label in the side nav: "Tokens for programs that send jobs". */
  readonly hint: string;
  readonly icon: IconName;
  readonly href: string;
}

/** A click on a section link; call event.preventDefault() to route in the app. */
export interface SettingsNavigateEvent {
  readonly section: SettingsSectionLink;
  readonly event: MouseEvent;
}

/**
 * The Settings page frame (Magic Patterns `SettingsShell`, L2-059): an app bar with the lockup,
 * "Back to <factory>" and the theme toggle; the section nav down the left from 992 px, tabs under
 * the heading below that; the page heading (h1 `#settings-title`, the skip link's target) with its
 * description and actions (`[tuttiSettingsActions]`), then the section's content.
 */
@Component({
  selector: 'tutti-settings-layout',
  templateUrl: './settings-layout.html',
  styleUrl: './settings-layout.scss',
  imports: [Icon, Lockup, FullScreenToggle, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'settings-layout' },
})
export class SettingsLayout {
  readonly sections = input.required<readonly SettingsSectionLink[]>();
  /** The id of the section shown. */
  readonly current = input.required<string>();
  /** Defaults to the current section's label. */
  readonly heading = input<string>();
  readonly description = input<string>();
  /** The factory the back link returns to; "Back to jobs" while it is not known. */
  readonly factoryName = input<string | null>(null);
  readonly backHref = input('/');
  readonly brandHref = input('/');
  readonly brandLabel = input('Tutti home');

  /** A click on "Back to …"; call preventDefault() to route in the app. */
  readonly back = output<MouseEvent>();
  readonly navigate = output<SettingsNavigateEvent>();

  protected readonly title = computed(
    () => this.heading() ?? this.sections().find((s) => s.id === this.current())?.label ?? 'Settings',
  );
}
