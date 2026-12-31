import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

interface Finding {
  criterion: number;
  outcome: 'pass' | 'fix' | 'descope' | 'withdrawn';
  evidence: string;
}

export interface Evaluation {
  criteria: string[];
  iteration: number;
  phase?: string;
  resolved?: Finding[];
  findings: Finding[];
  tickets: Finding[];
}

export interface StepEvaluation {
  title: string;
  jobId: string;
  lifecycle: 'Working' | 'Done';
  evaluation?: Evaluation;
}

@Component({
  selector: 'app-evaluation-progress',
  templateUrl: './evaluation-progress.html',
  styleUrl: './evaluation-progress.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EvaluationProgress {
  readonly evaluation = input.required<Evaluation>();
  readonly heading = input('Evaluation');
  protected readonly expanded = computed(() =>
    this.evaluation().tickets.length > 0 || this.evaluation().findings.some(f => f.outcome !== 'pass'));
  protected readonly rows = computed(() => {
    const { findings, criteria, tickets } = this.evaluation();
    const decisions = new Map([...findings, ...tickets].map(f => [f.criterion, f]));
    return criteria.map((criterion, index) => ({ criterion, decision: decisions.get(index) }));
  });
}
