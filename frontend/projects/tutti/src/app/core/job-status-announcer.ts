import { Injectable, effect, inject, untracked } from '@angular/core';
import { JobsStore, type JobStatus } from './jobs-store';
import { LiveAnnouncer } from './live-announcer';

const PHRASE: Record<JobStatus, string> = {
  Blocked: 'is blocked',
  Queued: 'is queued',
  Running: 'is running',
  Succeeded: 'succeeded',
  Failed: 'failed',
  Cancelled: 'was cancelled',
};

/**
 * Announces job status changes on the board through the polite live region (L2-056 AC3),
 * comparing each reload of the jobs list with the one before. The first load says nothing.
 */
@Injectable({ providedIn: 'root' })
export class JobStatusAnnouncer {
  private seen: Map<string, JobStatus> | null = null;

  constructor() {
    const jobs = inject(JobsStore);
    const live = inject(LiveAnnouncer);
    effect(() => {
      const items = jobs.items();
      if (jobs.state() !== 'ready') return;
      untracked(() => {
        const before = this.seen;
        this.seen = new Map(items.map((j) => [j.jobId, j.status]));
        if (!before) return;
        for (const job of items) {
          const was = before.get(job.jobId);
          if (was && was !== job.status) live.announce(`${job.title} ${PHRASE[job.status]}`);
        }
      });
    });
  }
}
