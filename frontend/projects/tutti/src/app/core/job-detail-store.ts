import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { filter } from 'rxjs';
import { RealtimeEvents } from './realtime-events';
import type { JobStatus } from './jobs-store';

/** What the user asked for (L2-020), as GET /api/jobs/{id} returns it. */
export interface JobDraftDetail {
  kind: string;
  title: string;
  prompt: string;
  repository?: { url: string; ref?: string | null } | null;
  requiredCapabilities: string[];
  priority: string;
  dependsOn: string[];
  dedupKey?: string | null;
  maxAttempts: number;
  pushBranch: boolean;
}

export interface JobResult {
  summary?: string | null;
  exitCode?: number | null;
  branch?: string | null;
  headCommit?: string | null;
}

/** A job's state (L2-016), as GET /api/jobs/{id} returns it. Null fields are left out. */
export interface JobDetail {
  jobId: string;
  draft: JobDraftDetail;
  status: JobStatus;
  createdBy: string;
  retryOf?: string | null;
  node?: string | null;
  attemptCount: number;
  cancelRequested: boolean;
  createdAt: string;
  startedAt?: string | null;
  completedAt?: string | null;
  lastHeartbeatAt?: string | null;
  result?: JobResult | null;
  reason?: string | null;
  supersededBy?: string | null;
}

export type DetailState = 'idle' | 'loading' | 'ready' | 'not-found' | 'error';

/** While a job runs, its recorded output is read again this often (L2-038 AC1: within 2 s). */
export const OUTPUT_POLL_MS = 2000;

/**
 * The job the detail drawer shows (L2-038): GET /api/jobs/{id} and its recorded output from
 * GET /api/jobs/{id}/output, reloaded on the `jobs` and `job:<id>` scopes. The output endpoint
 * is plain text until the live stream arrives (issue 062), so a running job's output is read
 * again every 2 s.
 */
@Injectable({ providedIn: 'root' })
export class JobDetailStore {
  private readonly http = inject(HttpClient);
  readonly id = signal<string | null>(null);
  readonly state = signal<DetailState>('idle');
  readonly job = signal<JobDetail | null>(null);
  readonly output = signal<readonly string[]>([]);
  private poll: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => this.id() !== null && (scopes.has(`job:${this.id()}`) || scopes.has('jobs'))))
      .subscribe(() => this.reload());
    inject(DestroyRef).onDestroy(() => {
      sub.unsubscribe();
      this.stopPolling();
    });
  }

  open(id: string): void {
    if (this.id() === id) return;
    this.stopPolling();
    this.id.set(id);
    this.job.set(null);
    this.output.set([]);
    this.state.set('loading');
    this.reload();
  }

  close(): void {
    this.stopPolling();
    this.id.set(null);
    this.job.set(null);
    this.output.set([]);
    this.state.set('idle');
  }

  reload(): void {
    const id = this.id();
    if (id === null) return;
    this.http.get<JobDetail>(`/api/jobs/${id}`).subscribe({
      next: (job) => {
        if (this.id() !== id) return;
        this.job.set(job);
        this.state.set('ready');
        this.loadOutput(id);
      },
      error: (e: HttpErrorResponse) => {
        if (this.id() !== id) return;
        this.state.set(e.status === 404 ? 'not-found' : this.job() ? 'ready' : 'error');
      },
    });
  }

  private loadOutput(id: string): void {
    this.stopPolling();
    this.http.get(`/api/jobs/${id}/output`, { responseType: 'text' }).subscribe({
      next: (text) => {
        if (this.id() !== id) return;
        this.output.set(text.split('\n').filter((line, i, all) => line !== '' || i < all.length - 1));
        if (this.job()?.status === 'Running') {
          this.poll = setTimeout(() => this.loadOutput(id), OUTPUT_POLL_MS);
        }
      },
      error: () => undefined,
    });
  }

  private stopPolling(): void {
    if (this.poll !== null) clearTimeout(this.poll);
    this.poll = null;
  }
}
