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
  readonly history = input(false);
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
      span: this.history() ? historySpan(activity, b) : computeBarSpan(activity, b),
      temporal: computeTemporalState(activity, now),
      duration: formatDuration(computeActivityDurationMs(activity)),
      progress: Math.max(
        0,
        Math.min(100, activity.progress ?? (activity.status === 'completed' ? 100 : 0)),
      ),
    }));
  });

  select(id: string): void {
    this.selectedActivityIdChange.emit(id);
  }
}

// The plan view gives every activity a 2% target. History has separate label buttons,
// so even a very short run can use its true scale instead of implying hours of work.
function historySpan(activity: PlanActivity, bounds: TimelineBounds) {
  const start = Math.max(bounds.start, activity.start);
  const end = Math.min(bounds.end, activity.end);
  const scale = 100 / (bounds.end - bounds.start);
  return {
    visible: end >= start,
    leftPercent: (start - bounds.start) * scale,
    widthPercent: (end - start) * scale,
  };
}
