import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import {
  ConditionSet,
  TelemetryReadingMap,
  evaluateConditionSet,
  toneLabel,
} from '../conditions/conditions-model';

@Component({
  selector: 'tutti-summary-widget-view',
  standalone: true,
  templateUrl: './summary-widget-view.html',
  styleUrl: './summary-widget-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SummaryWidgetView {
  readonly label = input.required<string>();
  readonly conditionSet = input.required<ConditionSet>();
  readonly readings = input<TelemetryReadingMap>({});
  readonly testMode = input<boolean>(false);

  readonly evaluation = computed(() => evaluateConditionSet(this.conditionSet(), this.readings()));
  readonly stateText = computed(() => toneLabel(this.evaluation().tone));
}
