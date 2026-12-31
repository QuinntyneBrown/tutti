import { EvaluationProgress } from '../evaluation-progress/evaluation-progress';
import { lifecycle } from '@tutti/components';
import { PromptReader } from '../prompt-reader/prompt-reader';
import { ChangeDetectionStrategy, Component, OnDestroy, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import {
  Button,
  CallbackStatus,
  DescriptionList,
  ErrorPage,
  Fact,
  Icon,
  InlineMessage,
  OutputLog,
  PageLayout,
  PriorityTag,
  SchemaCheck,
  Skeleton,
  StatusLabel,
  StatusTrack,
  ToastService,
  type CallbackView,
  type OutputLine,
  type Priority,
  type SchemaCheckState,
  causeLabel,
  formatSpan,
} from '@tutti/components';
import { NewJobDialog } from '../new-job-dialog/new-job-dialog';
import { JobDraftStore } from '../../core/job-draft-store';
import { ArtifactList } from '../artifact-list/artifact-list';
import { CancelJobDialog } from '../cancel-job-dialog/cancel-job-dialog';
import { Clock, clockTime, clockTimeSeconds, duration, waitFor } from '../../core/clock';
import {
  agentName,
  outputLineTone,
  refLabelOf,
  repositoryLabelOf,
  resumeTime,
  withoutCredentials,
} from '../../core/job-view';
import { type AgentRun, JobDetailStore, type JobDetail as JobDetailModel, type JobEvent } from '../../core/job-detail-store';
import { FactoryStore } from '../../core/factory-store';
import { JobsStore } from '../../core/jobs-store';
import { modelTierLabel } from '../../core/model-tiers';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';

type HistoryTone = '' | 'succeeded' | 'failed';

/** The first line of an output log that passed 10 MiB (L2-019 AC2). */
const TRUNCATED_MARKER = 'Output truncated';

/** How long an agent without events may be silent before its page says so. */
const QUIET_AFTER_MS = 10 * 60_000;

/** "412k tokens · $3.18 reported", or "Unavailable" when the agent reports neither. */
function reportedUsage(run: AgentRun | null | undefined): string {
  const tokens = (run?.inputTokens ?? 0) + (run?.outputTokens ?? 0);
  const parts = [
    tokens ? `${new Intl.NumberFormat('en', { notation: 'compact', maximumSignificantDigits: 3 }).format(tokens).toLowerCase()} tokens` : null,
    run?.costUsd != null ? `$${run.costUsd.toFixed(2)} reported` : null,
  ].filter(Boolean);
  return parts.length ? parts.join(' · ') : 'Unavailable';
}

/**
 * The job's own page at /jobs/:id (L2-038, MP Job Detail): under the app bar's **Jobs** link, which returns to the
 * list with its filters, the status, priority, short id and title with the actions, the status track, then the
 * facts (who sent it (L2-063 AC2), computer, timing, attempt, repository, needs, what it runs after and what waits on
 * it, the result), the prompt and the history (L2-053) beside the output. An unknown id reads "Job not found" (AC4).
 * The output is streamed (AC1, AC2; issue 062). **Cancel job** (AC5, issue 054) shows while the job is
 * Blocked, Queued or Running, and **Cancelling…** once a cancel is requested. **Retry** (AC3, issue 055) shows
 * for a Failed or Cancelled job and queues a new job linked by `retryOf`; a toast opens it.
 */
@Component({
  selector: 'app-job-detail',
  providers: [JobDraftStore],
  imports: [
    EvaluationProgress,
    PromptReader,
    NewJobDialog,
    PageLayout,
    ErrorPage,
    DescriptionList,
    Fact,
    StatusLabel,
    PriorityTag,
    StatusTrack,
    ArtifactList,
    OutputLog,
    SchemaCheck,
    CallbackStatus,
    InlineMessage,
    Skeleton,
    Button,
    Icon,
    CancelJobDialog,
    RouterLink,
  ],
  templateUrl: './job-detail.html',
  styleUrl: './job-detail.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobDetail implements OnDestroy {
  protected readonly lifecycle = lifecycle;
  protected readonly detail = inject(JobDetailStore);
  private readonly jobs = inject(JobsStore);
  private readonly node = inject(NodeInfoStore);
  private readonly peers = inject(PeersStore);
  private readonly now = inject(Clock).now;
  private readonly router = inject(Router);
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private readonly factory = inject(FactoryStore);

  /** The job id, from the route. */
  readonly id = input.required<string>();

  private readonly followDraft = inject(JobDraftStore);
  protected readonly followOpen = signal(false);
  protected readonly messageText = signal('');
  protected readonly sendingMessage = signal(false);
  protected readonly messageError = signal('');
  private pendingMessageId?: string;
  protected readonly messageNotice = computed(() => {
    const agent = this.job()?.run?.agent;
    return agent === 'claude' || agent === 'codex'
      ? "Sending a message stops the command running now and resumes the agent's session in the same checkout."
      : 'Sending a message stops the current run and starts a new session in the same checkout with its notes.';
  });

  protected sendMessage(): void {
    const j = this.job();
    const text = this.messageText().trim();
    if (!j || !text || this.sendingMessage()) return;
    if (text.length > 4000) {
      this.messageError.set('Keep the message within 4,000 characters.');
      return;
    }
    this.sendingMessage.set(true);
    this.messageError.set('');
    const messageId = this.pendingMessageId ?? (this.pendingMessageId = crypto.randomUUID());
    this.http.post(`/api/jobs/${j.jobId}/messages`, { messageId, text }).subscribe({
      next: () => {
        this.sendingMessage.set(false);
        this.messageText.set('');
        this.pendingMessageId = undefined;
        this.detail.retry();
      },
      error: () => {
        this.sendingMessage.set(false);
        this.messageError.set('Could not send the message. Try again.');
      },
    });
  }

  protected messageStatusLabel(status: 'waiting' | 'delivered' | 'too-late'): string {
    return status === 'delivered' ? 'Delivered' : status === 'too-late' ? 'Too late' : 'Waiting';
  }

  protected messageTime(iso: string): string {
    return clockTime(iso);
  }
  protected readonly job = this.detail.job;
  protected readonly factoryName = computed(() => this.factory.factory()?.name ?? this.node.node()?.name ?? null);
  /** The Jobs list as it was: the list's filters ride along in the query string (L2-063 AC7). */
  protected readonly backHref = computed(() => {
    this.id();
    return this.router.serializeUrl(this.router.createUrlTree(['/jobs'], { queryParamsHandling: 'preserve' }));
  });
  protected readonly priority = computed<Priority>(() => {
    const p = this.job()?.draft.priority;
    return p === 'high' || p === 'low' ? p : 'normal';
  });
  protected readonly modelTier = computed(() => modelTierLabel(this.job()?.draft.modelTier));
  protected readonly running = computed(() => this.job()?.status === 'Running');
  /** L2-027: a job that has not finished can be cancelled, once. */
  protected readonly canCancel = computed(() => {
    const j = this.job();
    return !!j && !j.cancelRequested && (j.status === 'Blocked' || j.status === 'Queued' || j.status === 'Running');
  });
  /** A cancel was requested and the computer running the job is stopping it. */
  protected readonly cancelPending = computed(() => this.job()?.status === 'Running' && !!this.job()?.cancelRequested);
  protected readonly confirmingCancel = signal(false);
  /** L2-032: the Blocked jobs that wait on this one, which a cancel cancels too. */
  protected readonly blockedOnIt = computed(() => {
    const id = this.id();
    return this.jobs.items().filter((s) => s.status === 'Blocked' && s.dependsOn?.includes(id)).map((s) => s.title);
  });
  /** L2-027 AC3: only a finished job that did not succeed can be retried. */
  protected readonly canRetry = computed(() => this.job()?.status === 'Failed' || this.job()?.status === 'Cancelled');
  protected readonly retrying = signal(false);
  protected readonly attempt = computed(() => {
    const j = this.job();
    if (!j) return '';
    if (j.evaluation) return String(j.evaluation.iteration);
    const n = j.status === 'Failed' ? Math.max(1, j.attemptCount) : Math.min(j.attemptCount + 1, j.draft.maxAttempts);
    return `${n} of ${j.draft.maxAttempts}`;
  });
  /** L2-270: how the previous attempt ended, and how long until the next one while the job waits for it. */
  protected readonly lastAttempt = computed(() => {
    const j = this.job();
    if (!j?.lastAttempt || (j.status !== 'Queued' && j.status !== 'Running')) return null;
    const code = j.lastAttempt.exitCode;
    return causeLabel(j.lastAttempt.cause) + (code ? ` · exit code ${code}` : '');
  });
  /** L2-272: how long the agent has been quiet, and the command or tool it runs. */
  protected readonly lastActivity = computed(() => {
    const j = this.job();
    if (j?.status !== 'Running' || !j.run?.activeAt) return null;
    return { ago: `${formatSpan(Math.max(0, this.now() - Date.parse(j.run.activeAt)))} ago`, doing: j.run.doing };
  });
  /** L2-273: an agent that prints only text is never stopped for silence, so the owner is told instead. */
  protected readonly quiet = computed(() => {
    const j = this.job();
    if (j?.status !== 'Running' || !j.run?.activeAt || j.run.structured) return null;
    const ms = this.now() - Date.parse(j.run.activeAt);
    return ms >= QUIET_AFTER_MS ? { lead: `No output for ${Math.floor(ms / 60_000)} min.` } : null;
  });
  protected readonly usage = computed(() => reportedUsage(this.job()?.run));
  protected readonly slept = computed(() => {
    const ms = this.job()?.sleptMs;
    return ms ? formatSpan(ms) : null;
  });
  protected readonly nextAttempt = computed(() => {
    const j = this.job();
    const left = j?.status === 'Queued' && j.notBefore ? Date.parse(j.notBefore) - this.now() : 0;
    return left > 0 ? `in ${formatSpan(left)}` : null;
  });
  protected readonly timing = computed(() => {
    const j = this.job();
    if (!j?.startedAt) return null;
    if (j.status === 'Running') {
      return { term: 'Running for', value: duration(this.now() - Date.parse(j.startedAt)), aside: ` · started ${clockTime(j.startedAt)}` };
    }
    if (j.completedAt) {
      return { term: 'Took', value: duration(Date.parse(j.completedAt) - Date.parse(j.startedAt)), aside: ` · finished ${clockTime(j.completedAt)}` };
    }
    return null;
  });
  protected readonly runsAfter = computed(() =>
    this.job()?.runsAfter ?? (this.job()?.draft.dependsOn ?? []).map((id) => {
      const s = this.jobs.items().find((j) => j.jobId === id);
      return { kind: 'job' as const, id, title: s?.title ?? `job ${id.slice(0, 8)}`, status: s?.status ?? null };
    }),
  );
  protected readonly waitingOnIt = computed(() => {
    const id = this.id();
    return this.job()?.waitingOnIt ?? this.jobs
      .items()
      .filter((j) => j.dependsOn?.includes(id))
      .map((j) => ({ kind: 'job' as const, id: j.jobId, title: j.title }));
  });
  protected readonly pendingStop = computed(() => {
    const job = this.job();
    if (!job || !this.cancelPending()) return null;
    const peer = this.peers.peers().find((p) => p.nodeId === job.node);
    const ago = (at: string) => formatSpan(Math.max(0, this.now() - Date.parse(at))) + ' ago';
    const requested = job.cancelRequestedAt ? 'Cancellation requested ' + ago(job.cancelRequestedAt) + '.' : 'Cancellation requested.';
    const evidence = job.lastHeartbeatAt ? 'Last runner update ' + ago(job.lastHeartbeatAt) + '.' : 'No runner update yet.';
    return {
      lead: peer?.status === 'offline' ? 'The computer is offline.' : 'Waiting for the computer to confirm it stopped.',
      message: requested + ' ' + evidence,
    };
  });

  /**
   * L2-069 AC7 (and L2-022 AC2): why no computer can take this queued job, as the node put it: the first sentence as the
   * bold lead, the rest with each missing capability in mono. None while every computer that can run it is busy.
   */
  protected readonly waiting = computed(() => {
    const j = this.job();
    const w = j?.status === 'Queued' ? j.waiting : null;
    if (!w || w.reason === 'all-busy') return null;
    const title = this.node.node()?.update?.jobs[0]?.title;
    if (w.reason === 'update-waiting' && title)
      return { lead: 'This computer is updating.', parts: monoParts(` Waiting for ${title} to finish before restarting.`, []) };
    if (w.until && w.agent)
      return { lead: `${agentName(w.agent)} is at its usage limit.`, parts: monoParts(` The job starts about ${resumeTime(w.until, this.now())}.`, []) };
    const [, lead = '', rest = w.message] = /^(.*?\.)\s+(.*)$/s.exec(w.message) ?? [];
    return { lead, parts: monoParts(lead ? ` ${rest}` : rest, w.capabilities ?? []) };
  });
  protected readonly failure = computed(() => {
    const j = this.job();
    if (j?.status !== 'Failed') return null;
    const attempt = `Failed on attempt ${Math.max(1, j.attemptCount)} of ${j.draft.maxAttempts}`;
    const again = 'Retry queues it again from attempt 1.';
    // An agent that exited with 0 failed on its output (L2-065, L2-066): say why, not "exited with code 0".
    if (j.result?.exitCode === 0 && j.result.summary) return `${attempt} · ${lowerFirst(j.result.summary)}. ${again}`;
    if (j.result?.exitCode != null) return `${attempt} · the agent exited with code ${j.result.exitCode}. ${again}`;
    return j.reason ? `${attempt} · ${j.reason}. ${again}` : `${attempt}. ${again}`;
  });
  /** L2-068: the times the key arrived, as clock times, when it arrived more than once. */
  protected readonly arrivals = computed(() => {
    const at = this.job()?.receivedAt ?? [];
    return at.length > 1 ? at.map((t) => clockTimeSeconds(t)) : null;
  });
  /** L2-068 AC7: "Sent 2 times, kept as one job.", naming the client that sent it again. */
  protected readonly sentAgain = computed(() => {
    const j = this.job();
    const times = j?.receivedAt?.length ?? 0;
    return j && times > 1 ? { times, client: j.client?.name ?? 'The client' } : null;
  });
  /** The Callback section (L2-073 AC8, L2-074 AC6): the address, the state, each attempt with clock times, and when the next is due. */
  protected readonly callback = computed<CallbackView | null>(() => {
    const callback = this.job()?.callback;
    if (!callback) return null;
    return {
      url: callback.url,
      state: callback.state,
      maxAttempts: callback.maxAttempts,
      nextIn: callback.nextAt ? waitFor(Date.parse(callback.nextAt) - this.now()) : null,
      attempts: callback.attempts.map((a) => ({
        at: a.at, time: clockTimeSeconds(a.at), result: a.result, delivered: a.delivered, sent: a.sent, manual: a.manual,
      })),
    };
  });
  /** L2-074 AC7: only the computer that took the job holds the callback's secret, so only it can send it again. */
  protected readonly canSendCallback = computed(() => {
    const here = this.node.node()?.nodeId;
    return !!here && this.job()?.createdBy === here;
  });
  protected readonly sendingCallback = signal(false);
  /** When the client confirmed a callback sent again from this page, as a clock time. */
  protected readonly callbackConfirmedAt = signal<string | null>(null);
  /** The Output schema section (L2-066 AC6): whether the output matched the schema the job asked for. */
  protected readonly schemaCheck = computed(() => {
    const j = this.job();
    const schema = j?.draft.output?.schema;
    if (!j || !schema) return { state: 'none' as SchemaCheckState, name: null, problems: [] };
    const name = typeof schema.title === 'string' && schema.title.trim() ? schema.title : null;
    const problems = (j.result?.outputErrors ?? []).map((e) => e.message);
    const state: SchemaCheckState = problems.length
      ? 'mismatched'
      : j.status === 'Succeeded'
        ? 'matched'
        : j.status === 'Failed' || j.status === 'Cancelled'
          ? 'unchecked'
          : 'waiting';
    return { state, name, problems };
  });
  /** L2-290 AC5: names and times only. */
  protected readonly toolCalls = computed(() =>
    (this.job()?.run?.tools ?? []).map((t) => ({ ...t, time: clockTimeSeconds(t.at) })),
  );
  protected readonly earlierCalls = computed(
    () => (this.job()?.run?.toolCalls ?? 0) - this.toolCalls().length,
  );
  protected readonly history = computed(() =>
    this.detail
      .events()
      .filter((e) => e.type !== 'JobHeartbeat')
      .map((e) => ({ time: clockTimeSeconds(e.at), at: e.at, ...this.describe(e) })),
  );
  protected readonly lines = computed<OutputLine[]>(() =>
    this.detail.output().map(({ at, text }) => ({
      time: at ? clockTimeSeconds(at) : '',
      text,
      tone: text === TRUNCATED_MARKER ? 'strong' : outputLineTone(text),
    })),
  );
  protected readonly repositoryLabel = repositoryLabelOf;
  protected readonly refLabel = refLabelOf;
  protected readonly withoutCredentials = withoutCredentials;
  protected readonly outputMeta = computed(() => {
    const j = this.job();
    if (!j?.node) return 'No output yet';
    const from = this.computer(j.node);
    if (j.status === 'Running') return `Streaming from ${from}`;
    const n = this.lines().length;
    return `From ${from} · ${n} ${n === 1 ? 'line' : 'lines'}`;
  });

  protected readonly clockTime = clockTime;

  constructor() {
    effect(() => {
      const id = this.id();
      this.followOpen.set(false);
      this.followDraft.reset();
      untracked(() => this.detail.open(id));
    });
    // Opened from a link or a bookmark, the page still names the jobs it waits on and the computers.
    if (this.jobs.state() === 'idle') this.jobs.load();
    if (this.peers.peers().length === 0) this.peers.load();
  }

  ngOnDestroy(): void {
    this.detail.close();
  }

  /** POST /api/jobs/{id}/retry, then a toast that opens the new job. */
  protected retry(): void {
    const j = this.job();
    if (!j || this.retrying()) return;
    this.retrying.set(true);
    this.http.post<{ jobId: string }>(`/api/jobs/${j.jobId}/retry`, null).subscribe({
      next: (result) => {
        this.retrying.set(false);
        this.toasts.show({
          tone: 'success',
          title: 'Retry queued',
          text: `“${j.draft.title}”`,
          action: 'View job',
          onAction: () => void this.router.navigate(['/jobs', result.jobId], { queryParamsHandling: 'preserve' }),
        });
      },
      error: () => {
        this.retrying.set(false);
        this.toasts.show({ tone: 'danger', title: "The job wasn't retried", text: "Tutti on this computer didn't answer. Try again." });
      },
    });
  }

  /** L2-074 AC7: Send callback again. The answer is the job, with the new attempt. */
  protected sendCallback(): void {
    const j = this.job();
    if (!j || this.sendingCallback()) return;
    this.sendingCallback.set(true);
    this.http.post<JobDetailModel>(`/api/jobs/${j.jobId}/callback/retry`, null).subscribe({
      next: (job) => {
        this.sendingCallback.set(false);
        this.detail.job.set(job);
        const last = job.callback?.attempts.at(-1);
        this.callbackConfirmedAt.set(job.callback?.state === 'sent' && last ? clockTimeSeconds(last.at) : null);
      },
      error: () => {
        this.sendingCallback.set(false);
        this.toasts.show({ tone: 'danger', title: "The callback wasn't sent", text: 'Tutti on this computer could not send it. Try again.' });
        this.detail.reload();
      },
    });
  }

  /** A plain click routes in the app; a click with a modifier opens the link as the browser would. */
  protected goBack(event: MouseEvent): void {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    void this.router.navigateByUrl(this.backHref());
  }

  protected computer(id: string | null | undefined): string {
    if (!id) return 'Not claimed yet';
    const here = this.node.node();
    if (here && id === here.nodeId) return here.name;
    return this.peers.names().get(id) ?? `computer ${id.slice(0, 8)}`;
  }

  protected short(commit: string | null | undefined): string {
    return commit ? commit.slice(0, 7) : '';
  }

  private describe(e: JobEvent): { text: string; tone: HistoryTone } {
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
        if (e.outputErrors?.length) return { text: 'Failed · the output does not match the schema', tone: 'failed' };
        const code = e.exitCode != null ? ` · exit code ${e.exitCode}` : '';
        return e.outcome === 'succeeded' ? { text: `Succeeded${code}`, tone: 'succeeded' } : { text: `Failed${code}`, tone: 'failed' };
      }
      case 'JobKeyReceived':
        return { text: `Sent again by ${this.job()?.client?.name ?? 'the client'} with the same key`, tone: '' };
      case 'JobCancelRequested':
        // L2-067: a client that cancelled its job is named, not the computer it asked.
        return { text: `Cancel requested by ${e.client?.name ?? this.computer(e.origin)}`, tone: '' };
      case 'JobCancelled':
        if (this.job()?.cancelledBy) return { text: `Cancelled by ${this.job()!.cancelledBy!.name}`, tone: 'failed' };
        return { text: e.reason ? `Cancelled · ${e.reason}` : 'Cancelled', tone: 'failed' };
      case 'JobRequeued':
        // L2-282
        if (e.hold != null) return { text: e.hold ? 'Held · its run reached a limit' : 'Released', tone: '' };
        return { text: e.reason ? `Back in the queue · ${e.reason}` : 'Back in the queue', tone: '' };
      case 'CallbackAttempted': {
        // L2-073: each try at the callback, in the words the Callback section uses.
        const result = e.result ?? '';
        if (e.delivered) return { text: `Callback sent · ${result}`, tone: '' };
        if (e.sent === false) return { text: `Callback not sent · ${result.replace(/^Not sent: /, '')}`, tone: '' };
        return { text: `Callback failed · ${result}`, tone: '' };
      }
      case 'JobSuperseded':
        return { text: `Retried as job ${e.by?.slice(0, 8) ?? ''}`, tone: '' };
      default:
        return { text: e.type, tone: '' };
    }
  }
}

/** "The output does not match the schema" → "the output does not match the schema", to follow a " · ". */
function lowerFirst(text: string): string {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

/** Splits `text` around each of `capabilities`, marking those parts mono (L2-069). */
function monoParts(text: string, capabilities: readonly string[]): { text: string; mono: boolean }[] {
  if (capabilities.length === 0) return [{ text, mono: false }];
  const names = new Set(capabilities);
  const pattern = new RegExp(`(${capabilities.map(escapeRegExp).join('|')})`);
  return text
    .split(pattern)
    .filter((part) => part !== '')
    .map((part) => ({ text: part, mono: names.has(part) }));
}

function escapeRegExp(text: string): string {
  return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}
