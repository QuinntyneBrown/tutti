import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import {
  ConditionEvaluation,
  ConditionSet,
  TelemetryReadingMap,
  evaluateConditionSet,
  toneLabel,
} from '../conditions/conditions-model';

@Component({
  selector: 'tutti-condition-widget-view',
  standalone: true,
  templateUrl: './condition-widget-view.html',
  styleUrl: './condition-widget-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConditionWidgetView {
  readonly label = input.required<string>();
  readonly conditionSet = input.required<ConditionSet>();
  readonly readings = input<TelemetryReadingMap>({});
  readonly testMode = input<boolean>(false);
  readonly actionLabel = input<string | null>(null);

  readonly action = output<ConditionEvaluation>();

  readonly evaluation = computed(() => evaluateConditionSet(this.conditionSet(), this.readings()));
  readonly stateText = computed(() => toneLabel(this.evaluation().tone));

  triggerAction(): void {
    this.action.emit(this.evaluation());
  }
}
