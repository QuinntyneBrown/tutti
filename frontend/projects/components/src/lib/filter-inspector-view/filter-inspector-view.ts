import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import {
  FilterConfig,
  FilterItem,
  FilterOperator,
  FilterRule,
  FilterScope,
  evaluateFilterRules,
} from '../conditions/conditions-model';

@Component({
  selector: 'tutti-filter-inspector-view',
  standalone: true,
  templateUrl: './filter-inspector-view.html',
  styleUrl: './filter-inspector-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FilterInspectorView {
  readonly config = input.required<FilterConfig>();
  readonly items = input<readonly FilterItem[]>([]);
  readonly availableSources = input<readonly string[]>([]);

  readonly configChange = output<FilterConfig>();

  readonly operators: readonly FilterOperator[] = ['equals', 'contains', 'gt', 'gte', 'lt', 'lte', 'between', 'in-set'];

  readonly evaluation = computed(() => evaluateFilterRules(this.config(), this.items()));

  setScope(scope: FilterScope): void {
    this.configChange.emit({ ...this.config(), scope });
  }

  addRule(): void {
    const cfg = this.config();
    const source = this.availableSources()[0] ?? 'value';
    const next: FilterRule = {
      id: `filter-${Date.now()}-${cfg.rules.length + 1}`,
      source,
      operator: 'contains',
      value: '',
      enabled: true,
    };
    this.configChange.emit({ ...cfg, rules: [...cfg.rules, next] });
  }

  removeRule(id: string): void {
    const cfg = this.config();
    this.configChange.emit({ ...cfg, rules: cfg.rules.filter((r) => r.id !== id) });
  }

  updateRule(id: string, patch: Partial<FilterRule>): void {
    const cfg = this.config();
    this.configChange.emit({
      ...cfg,
      rules: cfg.rules.map((r) => (r.id === id ? { ...r, ...patch } : r)),
    });
  }
}
