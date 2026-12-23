import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { EMPTY, expand, filter, forkJoin, reduce } from 'rxjs';
import { RealtimeEvents } from './realtime-events';

export type JobStatus = 'Blocked' | 'Queued' | 'Running' | 'Succeeded' | 'Failed' | 'Cancelled';

/** The client program that sent a job (L2-062, L2-063): its name when it sent it, and a command line or a web app. */
export interface JobClient {
  id: string;
  name: string;
  kind: 'cli' | 'web';
}

/** A row of GET /api/jobs. The API leaves null fields out, so they are optional here. */
/** Why no computer has taken a queued job (L2-069): the node's plain sentence, and the missing capabilities for `missing-capabilities`. */
export interface JobWaiting {
  reason: 'no-computer-accepting' | 'kind-not-accepted' | 'missing-capabilities' | 'no-agent' | 'all-busy';
  message: string;
  capabilities?: string[] | null;
}

export interface JobSummary {
  localOnly?: boolean;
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
  /** For a queued job no online computer can run, what the closest one lacks (L2-022 AC2). */
  missingCapabilities?: string[] | null;
  /** Why no computer has taken this queued job (L2-069). */
  waiting?: JobWaiting | null;
  /** Where it runs (L2-036 AC7): shown as repo@ref under the title. */
  repository?: { url: string; ref?: string | null } | null;
  /** The client that sent it; none for a job queued in the Tutti app (L2-063). */
  client?: JobClient | null;
  /** Its JSON output didn't match the schema it asked for (L2-066). */
  outputMismatched?: boolean | null;
  /** The client that cancelled it, when a client did (L2-067). */
  cancelledBy?: JobClient | null;
  /** How many times its Idempotency-Key arrived, when more than once (L2-068). */
  received?: number | null;
  /** Its callback's state, when it has one (L2-073, L2-074): the row says "callback retrying" or "callback failed". */
  callbackState?: 'waiting' | 'sent' | 'retrying' | 'failed' | null;
}

export interface JobPage {
  items: JobSummary[];
  total: number;
  nextCursor?: string | null;
}

export const DONE_PAGE = 50;
const ACTIVE_PAGE = 200;
/** Active jobs are all shown; this caps how many pages one reload follows. */
const ACTIVE_MAX_PAGES = 25;
const DONE_RELOAD_LIMIT = 200;

/**
 * The jobs list (L2-036): every active job, plus the done jobs newest first, 50 at a time
 * (AC3). Reloads whenever the `jobs` scope changes (L2-034), keeping as many done jobs as
 * were already shown.
 */
@Injectable({ providedIn: 'root' })
export class JobsStore {
  private readonly http = inject(HttpClient);
  private readonly active = signal<JobSummary[]>([]);
  private readonly done = signal<JobSummary[]>([]);
  private readonly doneCursor = signal<string | null>(null);
  private generation = 0;

  readonly items = computed(() => [...this.active(), ...this.done()]);
  readonly total = signal(0);
  readonly doneTotal = signal(0);
  readonly hasMoreDone = computed(() => this.doneCursor() !== null);
  readonly state = signal<'idle' | 'loading' | 'ready' | 'error'>('idle');

  constructor() {
    const sub = inject(RealtimeEvents)
      // `peers`: a computer coming or going changes which queued jobs can run (L2-022 AC2).
      .changes.pipe(filter((scopes) => scopes.has('jobs') || scopes.has('peers') || scopes.has('node')))
      .subscribe(() => this.load());
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  load(): void {
    if (this.state() === 'idle') this.state.set('loading');
    const generation = ++this.generation;
    const doneLimit = Math.min(DONE_RELOAD_LIMIT, Math.max(DONE_PAGE, this.done().length));
    forkJoin([this.allActive(), this.page('done', doneLimit)]).subscribe({
      next: ([active, done]) => {
        if (generation !== this.generation) return;
        this.active.set(active.items);
        this.done.set(done.items);
        this.doneCursor.set(done.nextCursor ?? null);
        this.doneTotal.set(done.total);
        this.total.set(active.total + done.total);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }

  loadMoreDone(): void {
    const cursor = this.doneCursor();
    if (cursor === null) return;
    this.page('done', DONE_PAGE, cursor).subscribe({
      next: (more) => {
        const seen = new Set(this.done().map((j) => j.jobId));
        this.done.update((jobs) => [...jobs, ...more.items.filter((j) => !seen.has(j.jobId))]);
        this.doneCursor.set(more.nextCursor ?? null);
        this.doneTotal.set(more.total);
      },
    });
  }

  /** Every active job: follows the cursor, 200 at a time (L2-052: the list handles 1,000). */
  private allActive() {
    let pages = 0;
    return this.page('active', ACTIVE_PAGE).pipe(
      expand((p) => (p.nextCursor && ++pages < ACTIVE_MAX_PAGES ? this.page('active', ACTIVE_PAGE, p.nextCursor) : EMPTY)),
      reduce((all, p) => ({ items: [...all.items, ...p.items], total: p.total, nextCursor: null }), { items: [] as JobSummary[], total: 0, nextCursor: null } as JobPage),
    );
  }

  private page(status: 'active' | 'done', limit: number, cursor?: string) {
    const params: Record<string, string | number> = { status, limit };
    if (cursor) params['cursor'] = cursor;
    return this.http.get<JobPage>('/api/jobs', { params });
  }
}
