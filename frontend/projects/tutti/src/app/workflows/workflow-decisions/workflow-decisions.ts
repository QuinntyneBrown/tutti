import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { DecisionFileRef, PauseDecision, WorkflowCard } from '../workflow';

const NAMES: Record<PauseDecision['decision'], string> = {
  approved: 'Approved',
  answered: 'Answered',
  'sent-back': 'Sent back',
  declined: 'Declined',
};
const time = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

/** What was decided at a pause, the latest round first (L2-286 AC5). */
@Component({
  selector: 'app-workflow-decisions',
  templateUrl: './workflow-decisions.html',
  styleUrl: './workflow-decisions.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowDecisions {
  readonly card = input.required<WorkflowCard>();
  readonly decisions = input.required<PauseDecision[]>();

  protected readonly rounds = computed(() =>
    this.decisions()
      .map((d, i) => ({
        name: NAMES[d.decision] + (this.decisions().length > 1 ? ', round ' + (i + 1) : ''),
        at: d.at,
        when: time.format(new Date(d.at)),
        reason: d.reason,
        answers: d.reason
          ? []
          : (this.card().decision?.questions ?? []).map((q) => ({
              text: q.text,
              value: this.show(d.answers?.[q.name]),
            })),
      }))
      .reverse(),
  );

  private show(answer: string | (string | DecisionFileRef)[] | undefined): string {
    if (!answer) return 'No answer';
    return typeof answer === 'string'
      ? answer
      : answer.map((a) => (typeof a === 'string' ? a : a.name)).join(', ');
  }
}
