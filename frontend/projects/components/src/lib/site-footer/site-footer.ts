import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Lockup } from '../lockup/lockup';
import type { SiteLink } from '../site-header/site-header';

/** The marketing site's footer (MP Tutti Site, Landing: Footer): lockup, domain and links. */
@Component({
  selector: 'tutti-site-footer',
  templateUrl: './site-footer.html',
  styleUrl: './site-footer.scss',
  imports: [Lockup],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'site-footer' },
})
export class SiteFooter {
  readonly domain = input('');
  readonly links = input<readonly SiteLink[]>([]);
}
