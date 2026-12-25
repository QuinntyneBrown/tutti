import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { HttpClient, httpResource } from '@angular/common/http';
import { Button, InlineMessage, causeLabel, type FeedbackTone } from '@tutti/components';
import { agentName, resumeTime } from '../../core/job-view';
import { WorkflowEmailSettings } from '../workflow-email-settings/workflow-email-settings';
import { WorkflowResumeDialog } from '../workflow-resume-dialog/workflow-resume-dialog';

/** What the node knows about a run (GET /api/workflows/{id}/notices). */
export interface WorkflowNotice {
  kind: string;
  agent?: string;
  until?: string;
  jobs?: number;
  step?: string;
  others?: number;
  cause?: string;
  attempts?: number;
  branch?: string;
  done?: number;
  total?: number;
  text?: string;
  steps?: string[];
  busy?: boolean;
}

/** What the owner can do about a notice. */
type Action = 'resume' | 'review' | 'email' | 'email-settings';

interface Message {
  tone: FeedbackTone;
  lead: string;
  text: string;
  actions?: { act: Action; label: string }[];
}

const HELD: Record<string, string> = {
  repeated: 'Rejected twice for the same reason:',
  rounds: 'Its tries are used up:',
  cancelled: 'It was cancelled.',
  rejected: 'The final verification was rejected:',
};

/** What holds a run up or needs its owner, above the run's graph (L1-032). */
@Component({
  selector: 'app-workflow-notices',
  imports: [Button, InlineMessage, WorkflowEmailSettings, WorkflowResumeDialog],
  templateUrl: './workflow-notices.html',
  styleUrl: './workflow-notices.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowNotices {
  readonly runId = input.required<string>();
  /** Changes whenever the run was read again, so the notices are too. */
  readonly revision = input<unknown>();
  /** The run was changed from here. */
  readonly changed = output<void>();
  /** Show the tasks that wait for approval. */
  readonly review = output<void>();
  protected readonly resuming = signal(false);
  protected readonly settings = signal(false);
  private readonly http = inject(HttpClient);
  private later?: ReturnType<typeof setTimeout>;
  private readonly notices = httpResource<WorkflowNotice[]>(
    () => `/api/workflows/${encodeURIComponent(this.runId())}/notices`,
  );
  protected readonly messages = computed(() =>
    (this.notices.hasValue() ? this.notices.value() : []).map(messageOf).filter((m) => m !== null),
  );

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.later));
    let first = true;
    effect(() => {
      this.revision();
      if (!first) untracked(() => this.notices.reload());
      first = false;
    });
  }

  protected act(action: Action): void {
    if (action === 'resume') this.resuming.set(true);
    else if (action === 'review') this.review.emit();
    else if (action === 'email-settings') this.settings.set(true);
    else this.retryEmail();
  }

  private retryEmail(): void {
    this.http.post(`/api/workflows/${encodeURIComponent(this.runId())}/retry-email`, null).subscribe({
      // It is on its way, or somebody else sent it. A new problem shows up here again.
      next: () => this.retried(),
      error: () => this.retried(),
    });
  }

  private retried(): void {
    this.settings.set(false);
    this.notices.reload();
    this.later = setTimeout(() => this.notices.reload(), 3000);
  }
}

const count = (n: number, one: string) => `${n} ${one}${n === 1 ? '' : 's'}`;

function messageOf(notice: WorkflowNotice): Message | null {
  const jobs = notice.jobs ?? 0;
  const wait = `${count(jobs, 'job')} ${jobs === 1 ? 'waits' : 'wait'}`;
  switch (notice.kind) {
    case 'email':
      return {
        tone: 'warning',
        lead: notice.cause === 'Missing' ? 'Email isn’t set up.' : 'Couldn’t send email.',
        text: 'The run goes on without it.',
        actions: [
          { act: 'email', label: 'Retry email' },
          { act: 'email-settings', label: 'Email settings' },
        ],
      };
    case 'gaps':
      return {
        tone: 'warning',
        lead: 'Completed with gaps.',
        text: `Skipped: ${(notice.steps ?? []).join(', ')}. Later steps were told what was missing.`,
      };
    case 'held': {
      const why = HELD[notice.cause ?? ''] ?? '';
      const said = notice.text ? ` ${notice.text.replace(/[.\s]*$/, '.')}` : '';
      return {
        tone: 'warning',
        lead: `${notice.step} needs you.`,
        text: `${why}${said}${notice.busy ? ' Other work continues.' : ''}`,
        actions: [{ act: 'review', label: 'Review tasks' }],
      };
    }
    case 'integrating':
      return {
        tone: 'info',
        lead: `Merging accepted changes into ${notice.branch ?? 'the default branch'}.`,
        text: `${notice.done ?? 0} of ${notice.total} merged.`,
      };
    case 'failed': {
      const others = notice.others ? ` and ${count(notice.others, 'other step')}` : '';
      const tries = (notice.attempts ?? 0) > 1 ? ` after ${notice.attempts} attempts` : '';
      const cancelled = jobs
        ? ` ${count(jobs, 'step')} ${jobs === 1 ? 'was' : 'were'} cancelled because of ${others ? 'them' : 'it'}.`
        : '';
      return {
        tone: 'danger',
        lead: `Failed at ${notice.step}${others}.`,
        text: `${causeLabel(notice.cause ?? 'unknown')}${tries}.${cancelled}`,
        actions: [{ act: 'resume', label: 'Resume run' }],
      };
    }
    case 'agent-limit':
      return {
        tone: 'warning',
        lead: `${agentName(notice.agent)} is at its usage limit.`,
        text: notice.until ? `${wait} until ${resumeTime(notice.until)}.` : `${wait}.`,
      };
    case 'agent-signed-out':
      return {
        tone: 'warning',
        lead: `${agentName(notice.agent)} is signed out.`,
        text: `${wait} until you sign in to it again.`,
      };
    default:
      return null;
  }
}
