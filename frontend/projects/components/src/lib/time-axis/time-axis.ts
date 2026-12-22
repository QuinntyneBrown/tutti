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

  readonly ticks = computed(() => computeAxisTicks(this.bounds(), this.tickCount()));
}
