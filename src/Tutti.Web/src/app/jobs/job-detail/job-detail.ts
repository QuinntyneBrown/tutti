import { A11yModule } from '@angular/cdk/a11y';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { filter, forkJoin } from 'rxjs';
import { Clock, clockTime, clockTimeSeconds, duration } from '../../core/clock';
import { JobStatus, JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';
import { RealtimeEvents } from '../../core/realtime-events';
import { StatusTrack } from '../status-track/status-track';

export interface JobDetailState {
  jobId: string;
  status: JobStatus;
  createdBy: string;
  node?: string | null;
  attemptCount: number;
  cancelRequested: boolean;
  createdAt: string;
  startedAt?: string | null;
  completedAt?: string | null;
  reason?: string | null;
  supersededBy?: string | null;
  retryOf?: string | null;
  result?: { summary?: string | null; exitCode?: number | null; branch?: string | null; headCommit?: string | null } | null;
  draft: {
    kind: string;
    title: string;
    prompt: string;
    priority: string;
    repository?: { url: string; ref?: string | null } | null;
    requiredCapabilities: string[];
    dependsOn: string[];
    maxAttempts: number;
    pushBranch: boolean;
  };
}

export interface LedgerEventView {
  type: string;
  origin: string;
  at: string;
  node?: string;
  outcome?: 'succeeded' | 'failed';
  exitCode?: number | null;
  reason?: string | null;
  by?: string;
}

/**
 * The job detail drawer (L2-038): status, draft, computer and attempts, timestamps,
 * dependencies and dependents, result and history (L2-053). Opened from `?job=<id>`, so it
 * can be linked to; it reloads when the `job:<id>` scope changes (L2-034). Live output
 * (slices 062-063) and Cancel and Retry (slices 054-055) come later.
 */
@Component({
  selector: 'app-job-detail',
  imports: [A11yModule, StatusTrack],
  templateUrl: './job-detail.html',
  styleUrl: './job-detail.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown.escape)': 'close()' },
})
export class JobDetail {
  private readonly http = inject(HttpClient);
  private readonly jobs = inject(JobsStore);
  private readonly node = inject(NodeInfoStore);
  private readonly now = inject(Clock).now;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private generation = 0;

  readonly jobId = input.required<string>();
  readonly closed = output<void>();

  protected readonly state = signal<'loading' | 'ready' | 'not-found' | 'error'>('loading');
  protected readonly job = signal<JobDetailState | null>(null);
  protected readonly events = signal<LedgerEventView[]>([]);

  protected readonly running = computed(() => this.job()?.status === 'Running');
  protected readonly attempt = computed(() => {
    const j = this.job();
    if (!j) return '';
    const n = j.status === 'Failed' ? Math.max(1, j.attemptCount) : Math.min(j.attemptCount + 1, j.draft.maxAttempts);
    return `${n} of ${j.draft.maxAttempts}`;
  });
  protected readonly timing = computed(() => {
    const j = this.job();
    if (!j?.startedAt) return null;
    if (j.status === 'Running') {
      return { term: 'Running for', value: `${duration(this.now() - Date.parse(j.startedAt))} · started ${clockTime(j.startedAt)}` };
    }
    if (j.completedAt) {
      return { term: 'Took', value: `${duration(Date.parse(j.completedAt) - Date.parse(j.startedAt))} · finished ${clockTime(j.completedAt)}` };
    }
    return null;
  });
  protected readonly runsAfter = computed(() =>
    (this.job()?.draft.dependsOn ?? []).map((id) => {
      const s = this.jobs.items().find((j) => j.jobId === id);
      return { id, title: s?.title ?? `job ${id.slice(0, 8)}`, status: s?.status ?? null };
    }),
  );
  protected readonly waitingOnIt = computed(() => {
    const id = this.jobId();
    return this.jobs.items().filter((j) => j.dependsOn?.includes(id)).map((j) => ({ id: j.jobId, title: j.title }));
  });
  protected readonly failure = computed(() => {
    const j = this.job();
    if (j?.status !== 'Failed') return null;
    const attempt = `Failed on attempt ${Math.max(1, j.attemptCount)} of ${j.draft.maxAttempts}`;
    if (j.result?.exitCode != null) return `${attempt} · the agent exited with code ${j.result.exitCode}.`;
    return j.reason ? `${attempt} · ${j.reason}.` : `${attempt}.`;
  });
  protected readonly history = computed(() =>
    this.events()
      .filter((e) => e.type !== 'JobHeartbeat')
      .map((e) => ({ time: clockTimeSeconds(e.at), at: e.at, ...this.describe(e) })),
  );

  protected readonly clockTime = clockTime;

  constructor() {
    effect(() => {
      this.jobId();
      untracked(() => {
        this.state.set('loading');
        this.load();
      });
    });
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => scopes.has(`job:${this.jobId()}`)))
      .subscribe(() => this.load());
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  load(): void {
    const id = this.jobId();
    const generation = ++this.generation;
    forkJoin([
      this.http.get<JobDetailState>(`/api/jobs/${id}`),
      this.http.get<LedgerEventView[]>(`/api/jobs/${id}/events`),
    ]).subscribe({
      next: ([job, events]) => {
        if (generation !== this.generation) return;
        const first = this.state() !== 'ready';
        this.job.set(job);
        this.events.set(events);
        this.state.set('ready');
        // The loading view is replaced, so give focus to the drawer's close button.
        if (first) queueMicrotask(() => this.host.nativeElement.querySelector<HTMLElement>('.drawer__header .btn')?.focus());
      },
      error: (error: HttpErrorResponse) => {
        if (generation !== this.generation) return;
        this.state.set(error.status === 404 ? 'not-found' : 'error');
      },
    });
  }

  protected close(): void {
    this.closed.emit();
  }

  protected back(event: Event): void {
    event.preventDefault();
    this.close();
  }

  protected computer(id: string | null | undefined): string {
    if (!id) return 'Not claimed yet';
    return id === this.node.node()?.nodeId ? this.node.node()!.name : `computer ${id.slice(0, 8)}`;
  }

  protected short(commit: string | null | undefined): string {
    return commit ? commit.slice(0, 7) : '';
  }

  private describe(e: LedgerEventView): { text: string; tone: '' | 'succeeded' | 'failed' } {
    switch (e.type) {
      case 'JobCreated':
        return { text: `Queued on ${this.computer(e.origin)}`, tone: '' };
      case 'JobClaimIntent':
        return { text: `${this.computer(e.node)} asked to run it`, tone: '' };
      case 'JobClaimed':
        return { text: `Claimed by ${this.computer(e.node)}`, tone: '' };
      case 'JobStarted':
        return { text: `Started on ${this.computer(e.node)}`, tone: '' };
      case 'JobCompleted': {
        const code = e.exitCode != null ? ` · exit code ${e.exitCode}` : '';
        return e.outcome === 'succeeded' ? { text: `Succeeded${code}`, tone: 'succeeded' } : { text: `Failed${code}`, tone: 'failed' };
      }
      case 'JobCancelRequested':
        return { text: `Cancel requested by ${this.computer(e.origin)}`, tone: '' };
      case 'JobCancelled':
        return { text: e.reason ? `Cancelled · ${e.reason}` : 'Cancelled', tone: 'failed' };
      case 'JobRequeued':
        return { text: e.reason ? `Back in the queue · ${e.reason}` : 'Back in the queue', tone: '' };
      case 'JobSuperseded':
        return { text: `Retried as job ${e.by?.slice(0, 8) ?? ''}`, tone: '' };
      default:
        return { text: e.type, tone: '' };
    }
  }
}
