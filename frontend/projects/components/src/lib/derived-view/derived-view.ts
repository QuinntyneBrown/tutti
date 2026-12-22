import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import {
  ConditionSet,
  DerivedSpec,
  TelemetryReadingMap,
  evaluateDerived,
} from '../conditions/conditions-model';

@Component({
  selector: 'tutti-derived-view',
  standalone: true,
  templateUrl: './derived-view.html',
  styleUrl: './derived-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DerivedView {
  readonly spec = input.required<DerivedSpec>();
  readonly readings = input<TelemetryReadingMap>({});
  readonly conditionSet = input<ConditionSet | null>(null);
  readonly testMode = input<boolean>(false);

  readonly result = computed(() =>
    evaluateDerived(this.spec(), this.readings(), this.conditionSet()),
  );
}
