import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { JobSummary } from '../../core/jobs-store';
import { duration } from '../../core/clock';
import { StatusTrack } from '../status-track/status-track';

/** One job in the list: kind, title and priority, computer, status track and time. */
@Component({
  selector: 'app-job-row',
  imports: [StatusTrack],
  templateUrl: './job-row.html',
  styleUrl: './job-row.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobRow {
  readonly job = input.required<JobSummary>();
  readonly computer = input<string | null>(null);
  readonly now = input.required<number>();
  readonly open = output<string>();

  protected readonly note = computed(() => {
    const job = this.job();
    switch (job.status) {
      case 'Blocked':
        return job.dependsOn.length === 1 ? 'Waits for 1 job' : `Waits for ${job.dependsOn.length} jobs`;
      case 'Queued':
        return [job.attemptCount > 0 ? `Attempt ${job.attemptCount + 1} of ${job.maxAttempts}` : null, `queued ${ago(this.now() - Date.parse(job.createdAt))}`]
          .filter(Boolean)
          .join(' · ');
      case 'Failed':
      case 'Cancelled':
        return job.reason;
      default:
        return null;
    }
  });

  protected readonly time = computed(() => {
    const job = this.job();
    if (job.status === 'Blocked') return 'blocked';
    if (job.status === 'Queued') return 'waiting';
    if (!job.startedAt) return '—';
    const end = job.status === 'Running' ? this.now() : Date.parse(job.completedAt ?? job.startedAt);
    return duration(end - Date.parse(job.startedAt));
  });

  protected readonly timeTone = computed(() => {
    switch (this.job().status) {
      case 'Succeeded':
        return 'job-row__time job-row__time--succeeded';
      case 'Failed':
        return 'job-row__time job-row__time--failed';
      case 'Running':
        return 'job-row__time';
      default:
        return 'job-row__time job-row__time--quiet';
    }
  });
}

function ago(ms: number): string {
  const minutes = Math.floor(ms / 60_000);
  if (minutes < 1) return 'just now';
  if (minutes < 60) return `${minutes} min ago`;
  return `${Math.floor(minutes / 60)} h ago`;
}
