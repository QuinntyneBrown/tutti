import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { EMPTY, expand, filter, forkJoin, of, reduce } from 'rxjs';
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
  reason: 'update-waiting' | 'no-computer-accepting' | 'no-other-computer' | 'missing-capabilities' | 'no-agent' | 'all-busy' | 'agent-limit' | 'agent-signed-out' | 'run-limit';
  message: string;
  capabilities?: string[] | null;
  /** The suspended agent, and when its usage limit is expected to reset (L2-271). */
  agent?: string | null;
  until?: string | null;
}

export interface JobSummary {
  localOnly?: boolean;
  externalOnly?: boolean;
  jobId: string;
  targetRepository?: string;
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
  dependsOnWorkflows?: string[];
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

/** Computer groups the server filters by with `place` (L2-264); any other choice is a node id. */
const PLACES = new Set(['others', 'local-only', 'external-only']);

/** What the loaded history is narrowed to: a computer or group, and for failed jobs a window in minutes (L2-264). */
interface Scope {
  readonly node: string | null;
  readonly within: number | null;
}

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/**
 * The jobs list (L2-036, L2-262): every active job, plus the newest done and failed jobs, 50 at a
 * time (AC3, L2-262 AC1). When a specific computer is filtered and unloaded server pages exist,
 * loads node-scoped done and failed pages (L2-262 AC2); a computer group or a Failed within window
 * does the same (L2-264 AC3). Reloads whenever the `jobs` scope changes
 * (L2-034), keeping as many jobs as were already shown.
 */
@Injectable({ providedIn: 'root' })
export class JobsStore {
  private readonly http = inject(HttpClient);
  private readonly active = signal<JobSummary[]>([]);
  private readonly done = signal<JobSummary[]>([]);
  private readonly doneCursor = signal<string | null>(null);
  private readonly failed = signal<JobSummary[]>([]);
  private readonly failedCursor = signal<string | null>(null);
  private readonly scope = signal<Scope | null>(null);
  private readonly nodeDoneCursor = signal<string | null>(null);
  private readonly nodeFailedCursor = signal<string | null>(null);
  private generation = 0;
  private nodeGeneration = 0;

  readonly items = computed(() => [...this.active(), ...this.done()]);
  readonly activeItems = computed(() => this.active());
  readonly failedItems = computed(() => this.failed());
  readonly total = signal(0);
  readonly doneTotal = signal(0);
  readonly failedTotal = signal(0);
  readonly hasMoreDone = computed(() => this.doneCursor() !== null);
  readonly hasMoreFailed = computed(() => this.failedCursor() !== null);
  readonly nodeDone = signal<JobSummary[] | null>(null);
  readonly nodeDoneTotal = signal(0);
  readonly hasMoreNodeDone = computed(() => this.nodeDoneCursor() !== null);
  readonly nodeFailed = signal<JobSummary[] | null>(null);
  readonly nodeFailedTotal = signal(0);
  readonly hasMoreNodeFailed = computed(() => this.nodeFailedCursor() !== null);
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
    const failedLimit = Math.min(DONE_RELOAD_LIMIT, Math.max(DONE_PAGE, this.failed().length));
    forkJoin([this.allActive(), this.page('done', doneLimit), this.page('failed', failedLimit)]).subscribe({
      next: ([active, done, failed]) => {
        if (generation !== this.generation) return;
        this.active.set(active.items);
        this.done.set(done.items);
        this.doneCursor.set(done.nextCursor ?? null);
        this.doneTotal.set(done.total);
        this.failed.set(failed.items);
        this.failedCursor.set(failed.nextCursor ?? null);
        this.failedTotal.set(failed.total);
        this.total.set(active.total + done.total);
        this.state.set('ready');
        const scoped = this.scope();
        if (scoped && this.hasUnloaded(scoped)) {
          this.fetchNodeScope(scoped, true);
        } else {
          this.clearNodeScopeData();
        }
      },
      error: () => this.state.set('error'),
    });
  }

  /**
   * Narrows the history to a computer or group, and failed jobs to the last `within` minutes, when
   * unloaded server pages exist (L2-262 AC2, L2-264 AC3).
   */
  selectNode(node: string | null, within: number | null = null): void {
    const valid = node && (PLACES.has(node) || GUID.test(node)) ? node : null;
    const scope: Scope | null = valid || within ? { node: valid, within } : null;
    const before = this.scope();
    if (scope?.node === before?.node && scope?.within === before?.within) {
      if (scope && this.hasUnloaded(scope) && this.nodeDone() === null && this.nodeFailed() === null) {
        this.fetchNodeScope(scope, false);
      }
      return;
    }
    this.scope.set(scope);
    this.clearNodeScopeData();
    if (scope && this.hasUnloaded(scope)) this.fetchNodeScope(scope, false);
  }

  /** A window narrows failed jobs only, so more done jobs matter only when a computer is chosen. */
  private hasUnloaded(scope: Scope): boolean {
    return this.hasMoreFailed() || (scope.node !== null && this.hasMoreDone());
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

  loadMoreFailed(): void {
    const cursor = this.failedCursor();
    if (cursor === null) return;
    this.page('failed', DONE_PAGE, cursor).subscribe({
      next: (more) => {
        const seen = new Set(this.failed().map((j) => j.jobId));
        this.failed.update((jobs) => [...jobs, ...more.items.filter((j) => !seen.has(j.jobId))]);
        this.failedCursor.set(more.nextCursor ?? null);
        this.failedTotal.set(more.total);
      },
    });
  }

  loadMoreNodeDone(): void {
    const scope = this.scope();
    const cursor = this.nodeDoneCursor();
    if (!scope || cursor === null) return;
    const generation = this.nodeGeneration;
    this.page('done', DONE_PAGE, cursor, scope).subscribe({
      next: (more) => {
        if (generation !== this.nodeGeneration) return;
        const current = this.nodeDone() ?? [];
        const seen = new Set(current.map((j) => j.jobId));
        this.nodeDone.set([...current, ...more.items.filter((j) => !seen.has(j.jobId))]);
        this.nodeDoneCursor.set(more.nextCursor ?? null);
        this.nodeDoneTotal.set(more.total);
      },
    });
  }

  loadMoreNodeFailed(): void {
    const scope = this.scope();
    const cursor = this.nodeFailedCursor();
    if (!scope || cursor === null) return;
    const generation = this.nodeGeneration;
    this.page('failed', DONE_PAGE, cursor, scope).subscribe({
      next: (more) => {
        if (generation !== this.nodeGeneration) return;
        const current = this.nodeFailed() ?? [];
        const seen = new Set(current.map((j) => j.jobId));
        this.nodeFailed.set([...current, ...more.items.filter((j) => !seen.has(j.jobId))]);
        this.nodeFailedCursor.set(more.nextCursor ?? null);
        this.nodeFailedTotal.set(more.total);
      },
    });
  }

  private clearNodeScopeData(): void {
    this.nodeGeneration++;
    this.nodeDone.set(null);
    this.nodeDoneCursor.set(null);
    this.nodeDoneTotal.set(0);
    this.nodeFailed.set(null);
    this.nodeFailedCursor.set(null);
    this.nodeFailedTotal.set(0);
  }

  private fetchNodeScope(scope: Scope, preserveShown: boolean): void {
    const generation = ++this.nodeGeneration;
    const doneLimit = preserveShown ? Math.min(DONE_RELOAD_LIMIT, Math.max(DONE_PAGE, this.nodeDone()?.length ?? 0)) : DONE_PAGE;
    const failedLimit = preserveShown ? Math.min(DONE_RELOAD_LIMIT, Math.max(DONE_PAGE, this.nodeFailed()?.length ?? 0)) : DONE_PAGE;
    const done = scope.node ? this.page('done', doneLimit, undefined, scope) : of(null);
    forkJoin([done, this.page('failed', failedLimit, undefined, scope)]).subscribe({
      next: ([done, failed]) => {
        if (generation !== this.nodeGeneration) return;
        this.nodeDone.set(done?.items ?? null);
        this.nodeDoneCursor.set(done?.nextCursor ?? null);
        this.nodeDoneTotal.set(done?.total ?? 0);
        this.nodeFailed.set(failed.items);
        this.nodeFailedCursor.set(failed.nextCursor ?? null);
        this.nodeFailedTotal.set(failed.total);
      },
      error: () => undefined,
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

  private page(status: 'active' | 'done' | 'failed', limit: number, cursor?: string, scope?: Scope) {
    const params: Record<string, string | number> = { status, limit };
    if (cursor) params['cursor'] = cursor;
    if (scope?.node) params[PLACES.has(scope.node) ? 'place' : 'node'] = scope.node;
    if (scope?.within && status === 'failed') params['within'] = scope.within;
    return this.http.get<JobPage>('/api/jobs', { params });
  }
}
