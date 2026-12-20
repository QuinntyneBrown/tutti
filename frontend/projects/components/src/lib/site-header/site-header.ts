import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';
import { Lockup } from '../lockup/lockup';
import { ThemeToggle } from '../theme-toggle/theme-toggle';

export interface SiteLink {
  readonly label: string;
  readonly href: string;
}

/**
 * The marketing site's sticky header (MP Tutti Site, Landing: Nav): the lockup
 * linking home, section links from 768 px, the theme toggle and a Download button.
 */
@Component({
  selector: 'tutti-site-header',
  templateUrl: './site-header.html',
  styleUrl: './site-header.scss',
  imports: [Button, Icon, Lockup, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'site-header' },
})
export class SiteHeader {
  readonly links = input<readonly SiteLink[]>([]);
  readonly homeHref = input('#top');
  readonly downloadHref = input('#get');
  readonly downloadLabel = input('Download');
}
