import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TimelineBounds, computeAxisTicks } from '../timeline/timeline-model';

@Component({
  selector: 'tutti-time-axis',
  standalone: true,
  templateUrl: './time-axis.html',
  styleUrl: './time-axis.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TimeAxis {
  readonly bounds = input.required<TimelineBounds>();
  readonly tickCount = input<number>(5);

  readonly local = input(false);
  readonly ticks = computed(() => {
    const ticks = computeAxisTicks(this.bounds(), this.tickCount());
    if (!this.local()) return ticks;
    const days = this.bounds().end - this.bounds().start >= 86400000;
    const format = new Intl.DateTimeFormat(undefined, {
      ...(days ? { month: 'short', day: 'numeric' } : {}),
      hour: '2-digit',
      minute: '2-digit',
      hour12: false,
    });
    return ticks.map((t) => ({ ...t, label: format.format(t.timestamp) }));
  });
}
