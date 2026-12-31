import type { TargetComputer } from './execution-placement';
import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { filter, forkJoin } from 'rxjs';
import { EVENT_SOURCE, EventSourceLike, RealtimeEvents } from './realtime-events';
import type { JobClient, JobStatus, JobWaiting } from './jobs-store';
import type { ModelTier } from './model-tiers';

/** What the user asked for (L2-020), as GET /api/jobs/{id} returns it. */
export interface JobDraftDetail {
  localOnly?: boolean;
  externalOnly?: boolean;
  targetComputer?: TargetComputer;
  title: string;
  prompt: string;
  repository?: { url: string; ref?: string | null } | null;
  requiredCapabilities: string[];
  priority: string;
  modelTier?: ModelTier | null;
  dependsOn: string[];
  dependsOnWorkflows?: string[];
  dependencyTrigger?: 'success' | 'failure' | 'either';
  dedupKey?: string | null;
  maxAttempts: number;
  pushBranch: boolean;
  reviewOnly?: boolean;
  /** The answer's format and, for json, the schema it must match (L2-065, L2-066). */
  output?: { format: 'text' | 'json'; schema?: { title?: unknown } | null } | null;
}

/** Where the output didn't match its schema: a JSON Pointer and a plain sentence (L2-066). */
export interface OutputError {
  path: string;
  message: string;
}

export interface JobResult {
  summary?: string | null;
  exitCode?: number | null;
  branch?: string | null;
  headCommit?: string | null;
  /** The agent's answer: a string for text, a JSON value for json (L2-065). */
  output?: unknown;
  /** Why the output didn't match its schema, at most 20 (L2-066). */
  outputErrors?: OutputError[] | null;
  /** Changes detected after a review-only job ended (L2-338). */
  reviewViolation?: { changedFiles: string[]; newCommits: string[]; pushedCommit?: string | null } | null;
  /** Results of owner-configured step verification commands (L2-339). */
  checks?: { name: string; passed: boolean; exitCode?: number | null; timedOut: boolean; durationMs: number; output: string; error?: string | null }[] | null;
}

/** A job's state (L2-016), as GET /api/jobs/{id} returns it. Null fields are left out. */
import type { ChainLink } from './runs-after';
export interface JobDetail {
  lifecycle?: 'Working' | 'Done';
  evaluation?: import('../jobs/evaluation-progress/evaluation-progress').Evaluation;
  runsAfter?: ChainLink[];
  waitingOnIt?: ChainLink[];
  jobId: string;
  draft: JobDraftDetail;
  status: JobStatus;
  createdBy: string;
  retryOf?: string | null;
  node?: string | null;
  attemptCount: number;
  cancelRequested: boolean;
  cancelRequestedAt?: string | null;
  createdAt: string;
  startedAt?: string | null;
  completedAt?: string | null;
  lastHeartbeatAt?: string | null;
  result?: JobResult | null;
  reason?: string | null;
  supersededBy?: string | null;
  /** The client that sent it; none for a job queued in the Tutti app (L2-063 AC2). */
  client?: JobClient | null;
  /** The client that cancelled it, when a client did (L2-067). */
  cancelledBy?: JobClient | null;
  /** The client's Idempotency-Key, and each time it arrived, creation first (L2-068). */
  idempotencyKey?: string | null;
  receivedAt?: string[] | null;
  /** Why no computer has taken it, while it is queued (L2-069). */
  waiting?: JobWaiting | null;
  /** The GitHub repository the job works on, as `owner/name`, when there is one (L2-308). */
  targetRepository?: string | null;
  /** The client's callback: its address, state and attempts, never its secret (L2-073). */
  callback?: JobCallback | null;
  /** How long the computer slept while it ran this job (L2-280). */
  sleptMs?: number;
  /** What the agent of the current or last run reports (L2-272). */
  run?: AgentRun | null;
  /** When a queued job may start its next attempt (L2-270). */
  notBefore?: string | null;
  /** How the previous attempt ended (L2-270). */
  lastAttempt?: { cause: string; summary?: string | null; exitCode?: number | null } | null;
  /** Owner messages sent to steer a running job (L2-340). */
  messages?: { messageId: string; text: string; sentAt: string; status: 'waiting' | 'delivered' | 'too-late'; handledAt?: string | null }[] | null;
}

/** What an agent reports about its run (L2-272). A missing field is one it doesn't report. */
export interface AgentRun {
  agent: string;
  /** The concrete model resolved for this run (L2-312). */
  model?: string;
  /** It reports events, not only text. */
  structured?: boolean;
  session?: string;
  activeAt?: string;
  /** The command or tool that is running. */
  doing?: string;
  turns?: number;
  inputTokens?: number;
  outputTokens?: number;
  costUsd?: number;
  /** The last calls of the job's tool servers, oldest first, and how many there were (L2-290). */
  tools?: { server: string; tool: string; at: string; failed?: boolean }[];
  toolCalls?: number;
}

/** One try at a job's callback (L2-073): when, the result in words, and whether it was delivered or sent at all. */
export interface JobCallbackAttempt {
  at: string;
  result: string;
  status?: number | null;
  ms?: number | null;
  delivered: boolean;
  sent: boolean;
  /** The owner asked for it with Send callback again (L2-074). */
  manual?: boolean;
}

export interface JobCallback {
  url: string;
  state: 'waiting' | 'sent' | 'retrying' | 'failed';
  attempts: JobCallbackAttempt[];
  maxAttempts: number;
  /** While retrying, when the next try is due (L2-074). */
  nextAt?: string | null;
}

/** One ledger event of the job (L2-053), as GET /api/jobs/{id}/events returns it. */
export interface JobEvent {
  type: string;
  origin: string;
  at: string;
  node?: string;
  outcome?: 'succeeded' | 'failed';
  exitCode?: number | null;
  reason?: string | null;
  /** On JobRequeued: whether its run's limit holds it (L2-282). */
  hold?: boolean;
  by?: string;
  /** On JobCancelRequested: the client that asked (L2-067). */
  client?: JobClient | null;
  /** On JobCompleted: why the output didn't match its schema (L2-066). */
  outputErrors?: OutputError[] | null;
  /** On CallbackAttempted: what came back, and whether it was delivered or sent at all (L2-073). */
  result?: string;
  delivered?: boolean;
  sent?: boolean;
}

export type DetailState = 'idle' | 'loading' | 'ready' | 'not-found' | 'error';

/** One recorded output line (L2-038), as the output stream sends it. */
export interface OutputEntry {
  /** ISO-8601 time the agent wrote it. */
  at: string;
  text: string;
}

/**
 * The job the detail drawer shows (L2-038): GET /api/jobs/{id}, its history from
 * GET /api/jobs/{id}/events (L2-053), reloaded when the `job:<id>` scope changes (L2-034), and its
 * output streamed from GET /api/jobs/{id}/output (issue 062): `snapshot` replaces the lines (so a
 * reconnect never repeats them), `output` appends, `end` closes the stream. An ended stream is
 * opened again when the job is seen Running.
 */
@Injectable({ providedIn: 'root' })
export class JobDetailStore {
  private readonly http = inject(HttpClient);
  readonly id = signal<string | null>(null);
  readonly state = signal<DetailState>('idle');
  readonly job = signal<JobDetail | null>(null);
  readonly events = signal<readonly JobEvent[]>([]);
  readonly output = signal<readonly OutputEntry[]>([]);
  private readonly createSource = inject(EVENT_SOURCE);
  private generation = 0;
  private source: EventSourceLike | null = null;
  /** Whether the stream was opened for the current job, so a finished job is read only once. */
  private streamed = false;

  constructor() {
    const sub = inject(RealtimeEvents)
      // L2-069 AC6: a queued job's reason follows the computers, so it is read again when they or this one's settings change.
      .changes.pipe(
        filter(
          (scopes) =>
            this.id() !== null &&
            (scopes.has(`job:${this.id()}`) || scopes.has('workflows') || (this.job()?.status === 'Queued' && (scopes.has('peers') || scopes.has('node')))),
        ),
      )
      .subscribe(() => this.reload());
    inject(DestroyRef).onDestroy(() => {
      sub.unsubscribe();
      this.closeStream();
    });
  }

  open(id: string): void {
    if (this.id() === id) return;
    this.closeStream();
    this.id.set(id);
    this.job.set(null);
    this.events.set([]);
    this.output.set([]);
    this.state.set('loading');
    this.reload();
  }

  close(): void {
    this.closeStream();
    this.generation++;
    this.id.set(null);
    this.job.set(null);
    this.events.set([]);
    this.output.set([]);
    this.state.set('idle');
  }

  /** Loads again after a failure, showing the loading state. */
  retry(): void {
    if (this.id() === null) return;
    this.state.set('loading');
    this.reload();
  }

  reload(): void {
    const id = this.id();
    if (id === null) return;
    const generation = ++this.generation;
    forkJoin([
      this.http.get<JobDetail>(`/api/jobs/${id}`),
      this.http.get<JobEvent[]>(`/api/jobs/${id}/events`),
    ]).subscribe({
      next: ([job, events]) => {
        if (generation !== this.generation) return;
        this.job.set(job);
        this.events.set(events);
        this.state.set('ready');
        if (this.source === null && (job.status === 'Running' || !this.streamed)) this.openStream(id);
      },
      error: (e: HttpErrorResponse) => {
        if (generation !== this.generation) return;
        this.state.set(e.status === 404 ? 'not-found' : this.job() ? 'ready' : 'error');
      },
    });
  }

  private openStream(id: string): void {
    this.streamed = true;
    const source = this.createSource(`/api/jobs/${id}/output`);
    this.source = source;
    const lines = (e: MessageEvent): OutputEntry[] => (JSON.parse(e.data) as { lines: OutputEntry[] }).lines;
    source.addEventListener('snapshot', (e) => {
      if (this.source === source) this.output.set(lines(e));
    });
    source.addEventListener('output', (e) => {
      if (this.source === source) this.output.update((all) => [...all, ...lines(e)]);
    });
    source.addEventListener('end', () => {
      source.close();
      if (this.source === source) this.source = null;
    });
  }

  private closeStream(): void {
    this.source?.close();
    this.source = null;
    this.streamed = false;
  }
}
