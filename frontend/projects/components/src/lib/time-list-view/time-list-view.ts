import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import {
  PlanActivity,
  TemporalState,
  computeActivityDurationMs,
  computeTemporalState,
  formatDuration,
} from '../plans/plans-model';
import { formatUtcTime } from '../timeline/timeline-model';

export type TimeListSort = 'start' | 'duration' | 'name' | 'status';

@Component({
  selector: 'tutti-time-list-view',
  standalone: true,
  templateUrl: './time-list-view.html',
  styleUrl: './time-list-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TimeListView {
  readonly activities = input<readonly PlanActivity[]>([]);
  readonly nowMs = input<number>(Date.now());
  readonly selectedActivityId = input<string | null>(null);

  readonly selectedActivityIdChange = output<string>();

  readonly query = signal('');
  readonly temporalFilter = signal<'all' | TemporalState>('all');
  readonly sortBy = signal<TimeListSort>('start');

  readonly enriched = computed(() => {
    const now = this.nowMs();
    return this.activities().map((activity) => ({
      activity,
      temporal: computeTemporalState(activity, now),
      durationMs: computeActivityDurationMs(activity),
      duration: formatDuration(computeActivityDurationMs(activity)),
      startLabel: formatUtcTime(activity.start),
    }));
  });

  readonly filteredRows = computed(() => {
    const q = this.query().trim().toLowerCase();
    const tf = this.temporalFilter();
    const sort = this.sortBy();

    const list = this.enriched().filter((item) => {
      if (tf !== 'all' && item.temporal !== tf) return false;
      if (q && !item.activity.name.toLowerCase().includes(q) && !item.activity.group.toLowerCase().includes(q)) {
        return false;
      }
      return true;
    });

    return [...list].sort((a, b) => {
      if (sort === 'duration') return b.durationMs - a.durationMs;
      if (sort === 'name') return a.activity.name.localeCompare(b.activity.name);
      if (sort === 'status') return a.activity.status.localeCompare(b.activity.status);
      return a.activity.start - b.activity.start;
    });
  });

  readonly selectedHiddenByFilter = computed(() => {
    const sel = this.selectedActivityId();
    if (!sel) return false;
    const exists = this.activities().some((a) => a.id === sel);
    if (!exists) return false;
    return !this.filteredRows().some((r) => r.activity.id === sel);
  });

  select(id: string): void {
    this.selectedActivityIdChange.emit(id);
  }
}
