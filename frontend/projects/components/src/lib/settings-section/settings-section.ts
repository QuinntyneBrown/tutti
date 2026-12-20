import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';
import { Skeleton } from '../skeleton/skeleton';

let nextId = 0;

/**
 * One part of a Settings section (Magic Patterns Settings Network `Section`, L2-076): an h2 heading and a hint
 * beside the content from 768 px, above it below that, under a 1px line. The section is named by its heading.
 * `loading` shows skeletons in place of the heading and hint; the content shows its own.
 * `<section tutti-settings-section heading="Address" hint="Put this in a client's settings, with its token.">`
 */
@Component({
  selector: 'section[tutti-settings-section]',
  templateUrl: './settings-section.html',
  styleUrl: './settings-section.scss',
  imports: [Skeleton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'settings-section',
    '[class.settings-section--last]': 'last()',
    '[attr.aria-labelledby]': 'loading() ? null : headingId',
  },
})
export class SettingsSection {
  readonly heading = input('');
  readonly hint = input('');
  /** The last part of the section: no padding under it. */
  readonly last = input(false, { transform: booleanAttribute });
  readonly loading = input(false, { transform: booleanAttribute });

  protected readonly headingId = `tutti-settings-section-${++nextId}`;
}
