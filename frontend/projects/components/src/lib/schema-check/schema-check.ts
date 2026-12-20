import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { Icon } from '../icon/icon';

/**
 * Where a job's JSON output stands against the schema it asked for (L2-066):
 * - `none`: no schema was asked for;
 * - `waiting`: the job has not finished;
 * - `unchecked`: the job ended without output to check;
 * - `matched` / `mismatched`: the output was checked.
 */
export type SchemaCheckState = 'none' | 'waiting' | 'unchecked' | 'matched' | 'mismatched';

/**
 * The Output schema section on a job's page (Magic Patterns Job Detail `SchemaSection`): an `h2` with the state on
 * its right, then one muted sentence naming the schema in mono and, for a mismatch, one line per reason.
 */
@Component({
  selector: 'tutti-schema-check',
  templateUrl: './schema-check.html',
  styleUrl: './schema-check.scss',
  imports: [Icon, NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'schema-check' },
})
export class SchemaCheck {
  readonly state = input<SchemaCheckState>('none');
  /** The schema's name, its `title`; "the schema" when it has none. */
  readonly schema = input<string | null>(null);
  /** Why it didn't match: one plain sentence each. */
  readonly problems = input<readonly string[]>([]);
  /** The heading's id, for the section's aria-labelledby. */
  readonly headingId = input('schema-check-title');

  protected readonly label = computed(() => {
    switch (this.state()) {
      case 'waiting':
        return 'Not checked yet';
      case 'unchecked':
        return 'Not checked';
      case 'matched':
        return 'Matched';
      case 'mismatched':
        return "Didn't match";
      default:
        return null;
    }
  });
  protected readonly named = computed(() => this.schema() ?? null);
}
