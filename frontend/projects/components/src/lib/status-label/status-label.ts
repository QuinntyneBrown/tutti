import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** A job's status on the board (L2-016). */
export type JobStatus = 'Blocked' | 'Queued' | 'Running' | 'Succeeded' | 'Failed' | 'Cancelled';
/** What the status label can say: a job status, or "Cancelling…" while a cancel is in flight. */
export type StatusLabelValue = JobStatus | 'Cancelling';

/** The job's status in 12px medium words, toned (Magic Patterns StatusLabel). */
@Component({
  selector: 'tutti-status-label',
  templateUrl: './status-label.html',
  styleUrl: './status-label.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'classes()' },
})
export class StatusLabel {
  readonly status = input.required<StatusLabelValue>();

  protected readonly classes = computed(() => `status-label status-label--${this.status().toLowerCase()}`);
  protected readonly text = computed(() => (this.status() === 'Cancelling' ? 'Cancelling…' : this.status()));
}
