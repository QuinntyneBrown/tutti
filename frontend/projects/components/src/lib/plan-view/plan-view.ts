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
  selector: 'tutti-plan-view',
  standalone: true,
  imports: [TimeAxis],
  templateUrl: './plan-view.html',
  styleUrl: './plan-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanView {
  readonly activities = input<readonly PlanActivity[]>([]);
  readonly bounds = input.required<TimelineBounds>();
  readonly nowMs = input<number>(Date.now());
  readonly selectedActivityId = input<string | null>(null);

  readonly selectedActivityIdChange = output<string>();

  readonly groups = computed(() => {
    const map = new Map<string, PlanActivity[]>();
    for (const a of this.activities()) {
      const list = map.get(a.group) ?? [];
      list.push(a);
      map.set(a.group, list);
    }
    const b = this.bounds();
    const now = this.nowMs();
    return [...map.entries()].map(([name, items]) => ({
      name,
      items: items
        .map((activity) => ({
          activity,
          span: computeBarSpan(activity, b),
          temporal: computeTemporalState(activity, now),
          duration: formatDuration(computeActivityDurationMs(activity)),
        }))
        .filter((x) => x.span.visible),
    }));
  });

  select(id: string): void {
    this.selectedActivityIdChange.emit(id);
  }
}
