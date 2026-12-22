import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import {
  PlanActivity,
  computeActivityDurationMs,
  computeBarSpan,
  computeTemporalState,
  formatDuration,
} from '../plans/plans-model';
import { TimeAxis } from '../time-axis/time-axis';
import { TimelineBounds } from '../timeline/timeline-model';

@Component({
  selector: 'tutti-gantt-view',
  standalone: true,
  imports: [TimeAxis],
  templateUrl: './gantt-view.html',
  styleUrl: './gantt-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GanttView {
  readonly activities = input<readonly PlanActivity[]>([]);
  readonly bounds = input.required<TimelineBounds>();
  readonly nowMs = input<number>(Date.now());
  readonly selectedActivityId = input<string | null>(null);

  readonly selectedActivityIdChange = output<string>();

  readonly rows = computed(() => {
    const b = this.bounds();
    const now = this.nowMs();
    return this.activities().map((activity) => ({
      activity,
      span: computeBarSpan(activity, b),
      temporal: computeTemporalState(activity, now),
      duration: formatDuration(computeActivityDurationMs(activity)),
      progress: Math.max(0, Math.min(100, activity.progress ?? (activity.status === 'completed' ? 100 : 0))),
    }));
  });

  select(id: string): void {
    this.selectedActivityIdChange.emit(id);
  }
}
