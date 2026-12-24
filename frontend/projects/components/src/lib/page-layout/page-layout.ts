import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Icon } from '../icon/icon';
import { Lockup } from '../lockup/lockup';
import { FullScreenToggle } from '../full-screen-toggle/full-screen-toggle';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

/**
 * The frame of a page of its own under the factory, such as a job's page (Magic Patterns Job Detail, L2-038): an
 * app bar with the back link ("← Jobs") first, then the lockup from 576 px, the factory name and the theme toggle;
 * then the main landmark (`#main`, the skip link's target) holding the content, at most 72rem wide.
 */
@Component({
  selector: 'tutti-page-layout',
  templateUrl: './page-layout.html',
  styleUrl: './page-layout.scss',
  imports: [Icon, Lockup, FullScreenToggle, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'page-layout' },
})
export class PageLayout {
  /** The back link's text: the page it returns to. */
  readonly backLabel = input('Jobs');
  readonly backHref = input('/');
  /** The factory this computer is in, beside the lockup; nothing while it is not known. */
  readonly factoryName = input<string | null>(null);

  /** A click on the back link; call preventDefault() to route in the app. */
  readonly back = output<MouseEvent>();
}
