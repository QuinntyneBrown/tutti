import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';
import { SkipLink } from '../skip-link/skip-link';

/**
 * The page frame (Magic Patterns Factory and Welcome screens): the skip link,
 * then the projected header (`tutti-top-bar` or any `[tuttiAppFrameHeader]`),
 * then the page's main content. `fixed` makes the frame exactly one screen tall
 * from 992 px so each panel scrolls inside itself (L2-055 AC3).
 */
@Component({
  selector: 'tutti-app-frame',
  templateUrl: './app-frame.html',
  styleUrl: './app-frame.scss',
  imports: [SkipLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'app',
    '[class.app--fixed]': 'fixed()',
  },
})
export class AppFrame {
  readonly fixed = input(false, { transform: booleanAttribute });
  /** The id the skip link moves focus to. */
  readonly skipTarget = input('main');
  readonly skipLabel = input('Skip to content');
}
