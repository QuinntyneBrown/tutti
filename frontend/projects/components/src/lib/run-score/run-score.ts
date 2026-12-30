import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Skeleton } from '../skeleton/skeleton';

/** The figures of one run, or of every run in a period (L2-269). Times are in milliseconds. */
export interface RunScoreFigures {
  readonly jobsCompleted: number;
  readonly elapsedMs: number;
  readonly agentMs: number;
  readonly waitingMs: number;
  readonly interventions: number;
  /** Null, or left out by the node, when nobody intervened. */
  readonly jobsPerIntervention?: number | null;
  /** How many jobs ended without success, by cause. */
  readonly causes?: Readonly<Record<string, number>>;
}

const CAUSES: Record<string, string> = {
  'agent-error': 'Agent error',
  'usage-limit': 'Usage limit',
  'sign-in': 'Sign-in',
  stalled: 'Stalled',
  'timed-out': 'Timed out',
  interrupted: 'Interrupted',
  checkout: 'Checkout',
  inputs: 'Input not available',
  'output-rejected': 'Output rejected',
  'reported-blocker': 'Reported blocker',
  'review-modified': 'Review modified code',
  check: 'Check failed',
  cancelled: 'Cancelled',
  unknown: 'Unknown',
};

/** The words for a cause from the node's fixed list. */
export function causeLabel(cause: string): string {
  return CAUSES[cause] ?? CAUSES['unknown'];
}

/** "2 h 05 min", "3 min 12 s" or "8 s". */
export function formatSpan(ms: number): string {
  const seconds = Math.max(0, Math.round(ms / 1000));
  const two = (n: number) => String(n).padStart(2, '0');
  if (seconds < 60) return `${seconds} s`;
  if (seconds < 3600) return `${Math.floor(seconds / 60)} min ${two(seconds % 60)} s`;
  const minutes = Math.round(seconds / 60);
  return `${Math.floor(minutes / 60)} h ${two(minutes % 60)} min`;
}

/**
 * How much work was finished between the owner's interventions (Magic Patterns "Unattended runs").
 * Put controls for the header in elements with `run-score-action`, and notes as plain content.
 */
@Component({
  selector: 'tutti-run-score',
  templateUrl: './run-score.html',
  styleUrl: './run-score.scss',
  imports: [Button, Skeleton],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'run-score', role: 'region', '[attr.aria-label]': 'heading()', '[attr.aria-busy]': 'loading() || null' },
})
export class RunScore {
  readonly heading = input('Run score');
  readonly figures = input<RunScoreFigures | null>(null);
  /** Runs in the period; leave unset for one run. */
  readonly runs = input<number | undefined>(undefined);
  readonly loading = input(false);
  readonly failed = input(false);
  readonly empty = input('No finished runs in this period.');
  readonly retry = output<void>();

  protected readonly facts = computed(() => {
    const score = this.figures();
    if (!score) return [];
    const runs = this.runs();
    return [
      ...(runs === undefined ? [] : [{ label: 'Runs', value: String(runs) }]),
      { label: 'Jobs completed', value: String(score.jobsCompleted) },
      ...(runs === undefined ? [{ label: 'Elapsed', value: formatSpan(score.elapsedMs) }] : []),
      { label: 'Agent time', value: formatSpan(score.agentMs) },
      { label: 'Waiting', value: formatSpan(score.waitingMs) },
      { label: 'Interventions', value: String(score.interventions) },
      {
        label: 'Jobs per intervention',
        value: score.jobsPerIntervention == null ? 'No interventions' : String(score.jobsPerIntervention),
      },
    ];
  });

  protected readonly causes = computed(() =>
    Object.entries(this.figures()?.causes ?? {})
      .sort((a, b) => b[1] - a[1])
      .map(([cause, count]) => `${causeLabel(cause)} ${count}`)
      .join(' · '),
  );
}
