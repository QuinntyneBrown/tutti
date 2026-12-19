import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';

/** A section of a drawer body with an optional 14px semibold title; `ruled` adds a line above. */
@Component({
  selector: 'tutti-drawer-section',
  templateUrl: './drawer-section.html',
  styleUrl: './drawer-section.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'drawer__section',
    '[class.drawer__section--ruled]': 'ruled()',
  },
})
export class DrawerSection {
  readonly heading = input<string>();
  readonly ruled = input(false, { transform: booleanAttribute });
}
