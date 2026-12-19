import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { filter } from 'rxjs';
import { RealtimeEvents } from './realtime-events';

export type JobStatus = 'Blocked' | 'Queued' | 'Running' | 'Succeeded' | 'Failed' | 'Cancelled';

/** A row of GET /api/jobs. The API leaves null fields out, so they are optional here. */
export interface JobSummary {
  jobId: string;
  kind: string;
  title: string;
  priority: string;
  status: JobStatus;
  node?: string | null;
  attemptCount: number;
  maxAttempts: number;
  cancelRequested: boolean;
  reason?: string | null;
  createdAt: string;
  startedAt?: string | null;
  completedAt?: string | null;
  dependsOn: string[];
}

export interface JobPage {
  items: JobSummary[];
  total: number;
  nextCursor: string | null;
}

/** The jobs list (GET /api/jobs), reloaded whenever the `jobs` scope changes (L2-034). */
@Injectable({ providedIn: 'root' })
export class JobsStore {
  private readonly http = inject(HttpClient);
  readonly items = signal<JobSummary[]>([]);
  readonly total = signal(0);
  readonly state = signal<'idle' | 'loading' | 'ready' | 'error'>('idle');

  constructor() {
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => scopes.has('jobs')))
      .subscribe(() => this.load());
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  load(): void {
    if (this.state() === 'idle') this.state.set('loading');
    this.http.get<JobPage>('/api/jobs', { params: { limit: 200 } }).subscribe({
      next: (page) => {
        this.items.set(page.items);
        this.total.set(page.total);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }
}
