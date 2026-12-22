import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import {
  ConditionCriterion,
  ConditionRule,
  ConditionSet,
  ConditionTone,
  ConditionTrigger,
  CriterionOperator,
  TelemetryReadingMap,
  evaluateConditionSet,
  toneLabel,
} from '../conditions/conditions-model';

@Component({
  selector: 'tutti-condition-set-view',
  standalone: true,
  templateUrl: './condition-set-view.html',
  styleUrl: './condition-set-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConditionSetView {
  readonly conditionSet = input.required<ConditionSet>();
  readonly liveReadings = input<TelemetryReadingMap>({});
  readonly availableSources = input<readonly string[]>([]);
  readonly testMode = input<boolean>(false);
  readonly testReadings = input<TelemetryReadingMap>({});

  readonly conditionSetChange = output<ConditionSet>();
  readonly testModeChange = output<boolean>();
  readonly testReadingsChange = output<TelemetryReadingMap>();

  readonly operators: readonly CriterionOperator[] = ['==', '!=', '>', '>=', '<', '<=', 'between', 'contains', 'defined'];
  readonly triggers: readonly ConditionTrigger[] = ['any', 'all', 'not'];
  readonly tones: readonly ConditionTone[] = ['neutral', 'info', 'success', 'warning', 'danger'];

  readonly activeReadings = computed(() => (this.testMode() ? this.testReadings() : this.liveReadings()));
  readonly evaluation = computed(() => evaluateConditionSet(this.conditionSet(), this.activeReadings()));
  readonly activeToneLabel = computed(() => toneLabel(this.evaluation().tone));

  readonly testSources = computed(() => {
    const keys = new Set<string>(this.availableSources());
    for (const c of this.conditionSet().conditions) {
      for (const crit of c.criteria) {
        if (crit.source) keys.add(crit.source);
      }
    }
    return [...keys];
  });

  toggleTestMode(checked: boolean): void {
    this.testModeChange.emit(checked);
  }

  updateTestReading(source: string, raw: string): void {
    const next: Record<string, number | string | boolean | null | undefined> = { ...this.testReadings() };
    if (raw.trim() === '') {
      delete next[source];
    } else {
      const parsed = Number(raw);
      next[source] = Number.isFinite(parsed) ? parsed : raw;
    }
    this.testReadingsChange.emit(next);
  }

  addCondition(): void {
    const set = this.conditionSet();
    const id = `cond-${Date.now()}-${set.conditions.length + 1}`;
    const source = this.availableSources()[0] ?? 'value';
    const nextRule: ConditionRule = {
      id,
      name: `Condition ${set.conditions.length + 1}`,
      trigger: 'any',
      criteria: [{ id: `${id}-c1`, source, operator: '>', value: 0 }],
      output: 'Alert',
      tone: 'warning',
    };
    this.conditionSetChange.emit({ ...set, conditions: [...set.conditions, nextRule] });
  }

  removeCondition(id: string): void {
    const set = this.conditionSet();
    this.conditionSetChange.emit({
      ...set,
      conditions: set.conditions.filter((c) => c.id !== id),
    });
  }

  updateRule(id: string, patch: Partial<ConditionRule>): void {
    const set = this.conditionSet();
    this.conditionSetChange.emit({
      ...set,
      conditions: set.conditions.map((c) => (c.id === id ? { ...c, ...patch } : c)),
    });
  }

  updateCriterion(ruleId: string, criterionId: string, patch: Partial<ConditionCriterion>): void {
    const set = this.conditionSet();
    this.conditionSetChange.emit({
      ...set,
      conditions: set.conditions.map((rule) =>
        rule.id !== ruleId
          ? rule
          : {
              ...rule,
              criteria: rule.criteria.map((c) => (c.id === criterionId ? { ...c, ...patch } : c)),
            },
      ),
    });
  }

  parseCriterionValue(raw: string): string | number {
    const trimmed = raw.trim();
    if (trimmed === '') return '';
    const num = Number(trimmed);
    return Number.isFinite(num) ? num : raw;
  }

  addCriterion(ruleId: string): void {
    const set = this.conditionSet();
    const source = this.availableSources()[0] ?? 'value';
    this.conditionSetChange.emit({
      ...set,
      conditions: set.conditions.map((rule) =>
        rule.id !== ruleId
          ? rule
          : {
              ...rule,
              criteria: [
                ...rule.criteria,
                { id: `${ruleId}-c${rule.criteria.length + 1}`, source, operator: '>', value: 0 },
              ],
            },
      ),
    });
  }

  removeCriterion(ruleId: string, criterionId: string): void {
    const set = this.conditionSet();
    this.conditionSetChange.emit({
      ...set,
      conditions: set.conditions.map((rule) =>
        rule.id !== ruleId
          ? rule
          : { ...rule, criteria: rule.criteria.filter((c) => c.id !== criterionId) },
      ),
    });
  }

  updateDefault(patch: { defaultOutput?: string; defaultTone?: ConditionTone }): void {
    this.conditionSetChange.emit({ ...this.conditionSet(), ...patch });
  }
}
