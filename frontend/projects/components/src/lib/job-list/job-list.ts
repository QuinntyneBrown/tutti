import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { ScrollingModule } from '@angular/cdk/scrolling';
import { Icon } from '../icon/icon';
import { KindTag } from '../kind-tag/kind-tag';
import { PriorityTag, type Priority } from '../priority-tag/priority-tag';
import { StatusTrack } from '../status-track/status-track';
import type { JobStatus } from '../status-label/status-label';

/** One job on the board, already worded for display. */
/** The client program that sent a job (L2-063): its name when it sent it, and whether it is a command line or a web app. */
export interface JobSender {
  readonly name: string;
  readonly kind: 'cli' | 'web';
}

export interface JobRow {
  readonly id: string;
  /** spec, design, implement, test, review or custom. */
  readonly kind: string;
  readonly title: string;
  readonly priority: Priority;
  /** Where it runs, as "ledger-api@main"; empty when not known. */
  readonly source: string;
  /** The client that sent it, shown before the source with its icon; none for a job queued in the Tutti app. */
  readonly sender?: JobSender | null;
  /** Joined after the source with " · ": "Waits for: …", "Attempt 2 of 3 · queued 3 min", "exit code 1". */
  readonly note?: string;
  /** `failed` sets the note in Signal ink; `warning`, in the warning colour and the sans face (L2-069). */
  readonly noteTone?: 'failed' | 'warning';
  /** After the note, what still needs a look: "callback retrying" or "callback failed" (MP JobRow followUp, L2-074). */
  readonly followUp?: string;
  /** `warning` while it is retrying; `failed`, in Signal ink. */
  readonly followUpTone?: 'failed' | 'warning';
  /** How many times its Idempotency-Key arrived, when more than once: "sent 2×" after the title (L2-068). */
  readonly sentTimes?: number;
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
 * The jobs board (Magic Patterns JobRow list, L2-036): Kind · Job (title, priority, the client
 * that sent it with its icon (L2-063), source and note) · Computer · Status track · Time. Each row is one button that emits `jobSelect`.
 * With `focusComputer` set, other computers' jobs dim to 40%. From 576 px five columns; under
 * that the track moves under the title and the computer hides. Lists longer than `virtualFrom`
 * render through a CDK virtual scroll viewport, so 1,000 jobs keep about 30 rows in the DOM (L2-052).
 */
@Component({
  selector: 'tutti-job-list',
  templateUrl: './job-list.html',
  styleUrl: './job-list.scss',
  imports: [KindTag, PriorityTag, StatusTrack, Icon, NgTemplateOutlet, ScrollingModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobList {
  readonly jobs = input.required<readonly JobRow[]>();
  readonly label = input('Jobs');
  /** The selected computer: jobs of every other computer dim. */
  readonly focusComputer = input<string | null>(null);
  /** A row was chosen; open its detail. */
  readonly jobSelect = output<JobRow>();
  /** Longer lists are virtualized. */
  readonly virtualFrom = input(100);
  /** A row's height in px, for the virtual scroll viewport. */
  readonly rowHeight = input(57);

  protected readonly virtual = computed(() => this.jobs().length > this.virtualFrom());
  protected readonly trackJob = (_: number, job: JobRow) => job.id;

  protected dim(job: JobRow): boolean {
    const focus = this.focusComputer();
    return focus !== null && job.computer !== focus;
  }
}
