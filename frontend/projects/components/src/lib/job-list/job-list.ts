import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { KindTag } from '../kind-tag/kind-tag';
import { PriorityTag, type Priority } from '../priority-tag/priority-tag';
import { StatusTrack } from '../status-track/status-track';
import type { JobStatus } from '../status-label/status-label';

/** One job on the board, already worded for display. */
export interface JobRow {
  readonly id: string;
  /** spec, design, implement, test, review or custom. */
  readonly kind: string;
  readonly title: string;
  readonly priority: Priority;
  /** Where it runs, as "ledger-api@main"; empty when not known. */
  readonly source: string;
  /** Joined after the source with " · ": "Waits for: …", "Attempt 2 of 3 · queued 3 min", "exit code 1". */
  readonly note?: string;
  /** `failed` sets the note in Signal ink. */
  readonly noteTone?: 'failed';
  /** The computer running or that ran it; null when not claimed. */
  readonly computer: string | null;
  readonly status: JobStatus;
  /** The job waited for other jobs. */
  readonly hasDependencies?: boolean;
  /** m:ss running, a clock time when done, "blocked" or "waiting". */
  readonly time: string;
  readonly timeTone?: 'succeeded' | 'failed' | 'quiet';
}

/**
 * The jobs board (Magic Patterns JobRow list, L2-036): Kind · Job (title, priority, source and
 * note) · Computer · Status track · Time. Each row is one button that emits `jobSelect`.
 * With `focusComputer` set, other computers' jobs dim to 40%. From 576 px five columns; under
 * that the track moves under the title and the computer hides.
 */
@Component({
  selector: 'tutti-job-list',
  templateUrl: './job-list.html',
  styleUrl: './job-list.scss',
  imports: [KindTag, PriorityTag, StatusTrack],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobList {
  readonly jobs = input.required<readonly JobRow[]>();
  readonly label = input('Jobs');
  /** The selected computer: jobs of every other computer dim. */
  readonly focusComputer = input<string | null>(null);
  /** A row was chosen; open its detail. */
  readonly jobSelect = output<JobRow>();

  protected dim(job: JobRow): boolean {
    const focus = this.focusComputer();
    return focus !== null && job.computer !== focus;
  }
}
