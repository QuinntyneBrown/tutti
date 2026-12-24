import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { httpResource } from '@angular/common/http';
import { Button, RunScore, SegmentedControl, formatSpan, type RunScoreFigures } from '@tutti/components';

interface Score extends RunScoreFigures {
  drawnPauses: number;
  estimated?: boolean;
  sleptMs?: number;
  estimatedRuns?: number;
  runs?: unknown[];
}

/** The score of one finished run, or of this computer's runs over 7 or 30 days (L2-269). */
@Component({
  selector: 'app-workflow-score',
  imports: [Button, RunScore, SegmentedControl],
  templateUrl: './workflow-score.html',
  styleUrl: './workflow-score.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowScore {
  /** Leave unset for the whole computer. */
  readonly runId = input<string>();
  protected readonly days = signal<string | number | null>(7);
  protected readonly periods = [
    { value: 7, label: '7 days' },
    { value: 30, label: '30 days' },
  ];
  protected readonly span = formatSpan;
  private readonly path = computed(() =>
    this.runId()
      ? `/api/workflows/${encodeURIComponent(this.runId()!)}/score`
      : `/api/workflows/score?days=${this.days()}`,
  );
  protected readonly download = computed(() => this.path() + '&download=true');
  protected readonly score = httpResource<Score>(() => this.path());
  protected readonly value = computed(() => (this.score.hasValue() ? this.score.value() : null));
  protected readonly figures = computed(() => {
    const value = this.value();
    return value && (this.runId() || value.runs?.length) ? value : null;
  });
}
