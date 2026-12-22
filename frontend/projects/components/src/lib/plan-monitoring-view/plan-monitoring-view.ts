import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { PlanActivity, computePlanSummary } from '../plans/plans-model';

@Component({
  selector: 'tutti-plan-monitoring-view',
  standalone: true,
  templateUrl: './plan-monitoring-view.html',
  styleUrl: './plan-monitoring-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanMonitoringView {
  readonly activities = input<readonly PlanActivity[]>([]);
  readonly nowMs = input<number>(Date.now());

  readonly summary = computed(() => computePlanSummary(this.activities(), this.nowMs()));
}
