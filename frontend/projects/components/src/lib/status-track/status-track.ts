import { ChangeDetectionStrategy, Component, booleanAttribute, computed, input } from '@angular/core';
import { lifecycle, type JobStatus } from '../status-label/status-label';

/** The four board columns a job moves through. */
const COLUMNS = ['blocked', 'queued', 'running', 'done'] as const;
type Column = (typeof COLUMNS)[number];

function columnOf(status: JobStatus): Column {
  switch (status) {
    case 'Blocked':
      return 'blocked';
    case 'Queued':
      return 'queued';
    case 'Running':
      return 'running';
    default:
      return 'done';
  }
}

/**
 * Where a job is on the board (Magic Patterns StatusTrack): four segments, Blocked · Queued ·
 * Running · Done. Past segments fill subtle; the current one is hatched, outlined, Signal with
 * a sheen, or toned by the result. A job with no dependencies skips Blocked.
 */
@Component({
  selector: 'tutti-status-track',
  templateUrl: './status-track.html',
  styleUrl: './status-track.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'status-track',
    role: 'img',
    '[attr.aria-label]': '"Status: " + label()',
  },
})
export class StatusTrack {
  readonly status = input.required<JobStatus>();
  /** The job waited for other jobs, so it passed through Blocked. */
  readonly hasDependencies = input(false, { transform: booleanAttribute });

  protected readonly label = computed(() => lifecycle(this.status()));
  protected readonly segments = computed(() => {
    const status = this.status();
    const at = COLUMNS.indexOf(columnOf(status));
    return COLUMNS.map((column, i) => {
      if (column === 'blocked' && !this.hasDependencies() && status !== 'Blocked') return 'skipped';
      if (i < at) return 'past';
      if (i > at) return '';
      return column === 'done' ? status.toLowerCase() : column;
    });
  });
}
