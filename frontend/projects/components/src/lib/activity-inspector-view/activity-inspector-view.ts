import { ChangeDetectionStrategy, Component, computed, input, linkedSignal, output } from '@angular/core';
import {
  ActivityStatus,
  ActivityUpdateRequest,
  PlanActivity,
  computeActivityDurationMs,
  computeTemporalState,
} from '../plans/plans-model';

@Component({
  selector: 'tutti-activity-inspector-view',
  standalone: true,
  templateUrl: './activity-inspector-view.html',
  styleUrl: './activity-inspector-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivityInspectorView {
  readonly activity = input<PlanActivity | null>(null);
  readonly nowMs = input<number>(Date.now());
  readonly readOnly = input<boolean>(false);
  readonly updateError = input<string | null>(null);

  readonly updateRequest = output<ActivityUpdateRequest>();

  readonly statuses: readonly ActivityStatus[] = ['planned', 'in-progress', 'completed', 'aborted'];

  readonly draftStatus = linkedSignal<ActivityStatus>(() => this.activity()?.status ?? 'planned');
  readonly draftDurationMin = linkedSignal<number>(() => {
    const a = this.activity();
    return a ? Math.max(1, Math.round(computeActivityDurationMs(a) / 60_000)) : 15;
  });
  readonly draftProgress = linkedSignal<number>(() => this.activity()?.progress ?? 0);

  readonly temporal = computed(() => {
    const a = this.activity();
    return a ? computeTemporalState(a, this.nowMs()) : null;
  });

  save(): void {
    const a = this.activity();
    if (!a || this.readOnly()) return;
    this.updateRequest.emit({
      id: a.id,
      status: this.draftStatus(),
      durationMinutes: Math.max(1, Math.round(this.draftDurationMin())),
      progress: Math.max(0, Math.min(100, Math.round(this.draftProgress()))),
    });
  }
}
