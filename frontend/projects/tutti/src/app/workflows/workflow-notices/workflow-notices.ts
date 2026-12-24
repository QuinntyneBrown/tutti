import { ChangeDetectionStrategy, Component, computed, effect, input, untracked } from '@angular/core';
import { httpResource } from '@angular/common/http';
import { InlineMessage, type FeedbackTone } from '@tutti/components';
import { agentName, resumeTime } from '../../core/job-view';

/** What the node knows about a run (GET /api/workflows/{id}/notices). */
export interface WorkflowNotice {
  kind: string;
  agent?: string;
  until?: string;
  jobs?: number;
}

interface Message {
  tone: FeedbackTone;
  lead: string;
  text: string;
}

/** What holds a run up or needs its owner, above the run's graph (L1-032). */
@Component({
  selector: 'app-workflow-notices',
  imports: [InlineMessage],
  templateUrl: './workflow-notices.html',
  styleUrl: './workflow-notices.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowNotices {
  readonly runId = input.required<string>();
  /** Changes whenever the run was read again, so the notices are too. */
  readonly revision = input<unknown>();
  private readonly notices = httpResource<WorkflowNotice[]>(
    () => `/api/workflows/${encodeURIComponent(this.runId())}/notices`,
  );
  protected readonly messages = computed(() =>
    (this.notices.hasValue() ? this.notices.value() : []).map(messageOf).filter((m) => m !== null),
  );

  constructor() {
    let first = true;
    effect(() => {
      this.revision();
      if (!first) untracked(() => this.notices.reload());
      first = false;
    });
  }
}

const count = (n: number, one: string) => `${n} ${one}${n === 1 ? '' : 's'}`;

function messageOf(notice: WorkflowNotice): Message | null {
  const jobs = notice.jobs ?? 0;
  const wait = `${count(jobs, 'job')} ${jobs === 1 ? 'waits' : 'wait'}`;
  switch (notice.kind) {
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
