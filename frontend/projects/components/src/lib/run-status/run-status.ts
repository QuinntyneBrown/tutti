import { lifecycle } from '../status-label/status-label';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon, type IconName } from '../icon/icon';

/** What a workflow run can say about itself. */
export type RunStatusValue =
  | 'Blocked'
  | 'Queued'
  | 'Running'
  | 'Paused'
  | 'Needs review'
  | 'Succeeded'
  | 'Completed with gaps'
  | 'Failed'
  | 'Cancelled';

const ICONS: Readonly<Record<string, IconName>> = {
  Blocked: 'clock',
  Queued: 'hourglass',
  Running: 'loader',
  Paused: 'pause',
  'Needs review': 'list-checks',
  Succeeded: 'circle-check',
  'Completed with gaps': 'triangle-alert',
  Failed: 'circle-x',
  Cancelled: 'ban',
};

/**
 * A run's status as an icon, a colour and a word (Magic Patterns Workflows page), so that Running and Failed never
 * look alike. A status this version does not know shows its word alone.
 */
@Component({
  selector: 'tutti-run-status',
  templateUrl: './run-status.html',
  styleUrl: './run-status.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'classes()' },
})
export class RunStatus {
  readonly status = input.required<RunStatusValue | (string & {})>();

  protected readonly label = computed(() => lifecycle(this.status()));
  protected readonly icon = computed(() => ICONS[this.status()]);
  protected readonly classes = computed(
    () => `run-status run-status--${this.status().toLowerCase().replaceAll(' ', '-')}`,
  );
}
