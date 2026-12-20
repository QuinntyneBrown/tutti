import { ChangeDetectionStrategy, Component, DOCUMENT, inject } from '@angular/core';
import { SiteFooter, SiteHeader, SkipLink, THEME_STORAGE_KEY, ThemeService } from '@tutti/components';
import { Developers } from './developers/developers';
import { GetStarted } from './get-started/get-started';
import { Hero } from './hero/hero';
import { HowItWorks } from './how-it-works/how-it-works';
import { Product } from './product/product';
import { Why } from './why/why';
import { FOOTER, NAV, SITE } from './content';

/**
 * The Tutti marketing page (issue 093), from the Magic Patterns design
 * "Tutti Site", screen "Landing". Light is the site's default theme.
 */
@Component({
  selector: 'tutti-marketing-root',
  templateUrl: './app.html',
  styleUrl: './app.scss',
  imports: [SkipLink, SiteHeader, SiteFooter, Hero, HowItWorks, Product, Why, Developers, GetStarted],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly nav = NAV;
  protected readonly footer = FOOTER;
  protected readonly site = SITE;

  constructor() {
    const storage = inject(DOCUMENT).defaultView?.localStorage;
    let stored: string | null = null;
    try {
      stored = storage?.getItem(THEME_STORAGE_KEY) ?? null;
    } catch {
      // Storage unavailable: fall through to the site's default.
    }
    if (!stored) inject(ThemeService).set('light');
  }
}
