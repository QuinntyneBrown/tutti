import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * A marketing section's heading and lead (MP Tutti Site, Landing: SectionHead).
 * Large tight lowercase title over a muted lead, at most 42rem wide.
 */
@Component({
  selector: 'tutti-section-head',
  templateUrl: './section-head.html',
  styleUrl: './section-head.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'section-head' },
})
export class SectionHead {
  readonly heading = input.required<string>();
  readonly lead = input('');
  /** The heading's id, for a section's aria-labelledby. */
  readonly headingId = input<string | null>(null);
}
