import { Injectable, effect, inject, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { ToastService, type ToastOptions } from '@tutti/components';
import { JobsStore, type JobStatus, type JobSummary } from './jobs-store';
import { NodeInfoStore } from './node-info';
import { computerName, duration, namesOf } from './job-view';
import { PeersStore } from './peers-store';
import { TabletMode } from './tablet-mode';

/**
 * Raises a toast when a job on the board starts, succeeds, fails or is cancelled (issue 027,
 * MP Factory toasts), comparing each reload of the jobs list with the one before; the first load
 * raises none. Each toast opens the job. They are `announce: false`: `JobStatusAnnouncer` speaks
 * the same changes through the batched live region (L2-056 AC3).
 */
@Injectable({ providedIn: 'root' })
export class JobToasts {
  private readonly toasts = inject(ToastService);
  private readonly router = inject(Router);
  private readonly node = inject(NodeInfoStore);
  private readonly peers = inject(PeersStore);
  private readonly tablet = inject(TabletMode);
  private seen: Map<string, JobStatus> | null = null;

  constructor() {
    const jobs = inject(JobsStore);
    effect(() => {
      const items = jobs.items();
      if (jobs.state() !== 'ready') return;
      untracked(() => {
        const before = this.seen;
        this.seen = new Map(items.map((j) => [j.jobId, j.status]));
        if (!before) return;
        for (const job of items) {
          const was = before.get(job.jobId);
          if (!was || was === job.status) continue;
          const toast = this.toastFor(job);
          if (toast) this.toasts.show({ ...toast, announce: false, onAction: () => this.open(job.jobId) });
        }
      });
    });
  }

  private toastFor(job: JobSummary): ToastOptions | null {
    const here = this.node.node();
    const names = namesOf(here, this.peers.names());
    const on = computerName(job.node, names);
    switch (job.status) {
      case 'Running':
        return { tone: 'info', title: 'Working', text: on ? `${job.title} is working on ${on}.` : `${job.title} is working.`, action: 'View job' };
      case 'Succeeded': {
        const took = job.startedAt && job.completedAt ? ` · ${duration(Date.parse(job.completedAt) - Date.parse(job.startedAt))}` : '';
        return { tone: 'success', title: 'Done', text: `${job.title}${took}`, action: 'View result' };
      }
      case 'Failed': {
        const code = /^exit code (-?\d+)$/.exec(job.reason ?? '');
        const what = code ? `exited with code ${code[1]}` : job.reason ? `failed: ${job.reason}` : 'failed';
        return { tone: 'danger', title: 'Done · Historical error', text: `${job.title} ${what}${on ? ` on ${on}` : ''}.`, action: 'View output' };
      }
      case 'Cancelled':
        return { tone: 'info', title: 'Done · Withdrawn', text: job.title, action: 'View job' };
      default:
        return null;
    }
  }

  private open(id: string): void {
    void this.router.navigate([this.tablet.active() ? '/tablet/jobs' : '/jobs', id]);
  }
}
