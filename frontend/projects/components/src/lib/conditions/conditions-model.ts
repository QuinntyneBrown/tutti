export type ConditionTone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
export type ConditionTrigger = 'any' | 'all' | 'not';
export type CriterionOperator = '==' | '!=' | '>' | '>=' | '<' | '<=' | 'between' | 'contains' | 'defined';

export interface ConditionCriterion {
  readonly id: string;
  readonly source: string;
  readonly operator: CriterionOperator;
  readonly value?: string | number;
  readonly valueHigh?: number;
}

export interface ConditionRule {
  readonly id: string;
  readonly name: string;
  readonly trigger: ConditionTrigger;
  readonly criteria: readonly ConditionCriterion[];
  readonly output: string;
  readonly tone: ConditionTone;
}

export interface ConditionSet {
  readonly id: string;
  readonly name: string;
  readonly conditions: readonly ConditionRule[];
  readonly defaultOutput: string;
  readonly defaultTone: ConditionTone;
}

export type TelemetryReadingValue = number | string | boolean | null | undefined;
export type TelemetryReadingMap = Readonly<Record<string, TelemetryReadingValue>>;

export interface ConditionEvaluation {
  readonly matchedRuleId: string | null;
  readonly matchedRuleName: string;
  readonly output: string;
  readonly tone: ConditionTone;
  readonly isDefault: boolean;
  readonly missingSources: readonly string[];
}

export type DerivedOperation = 'add' | 'subtract' | 'multiply' | 'divide' | 'avg' | 'min' | 'max' | 'condition';

export interface DerivedSpec {
  readonly label: string;
  readonly operation: DerivedOperation;
  readonly sources: readonly string[];
  readonly unit?: string;
  readonly precision?: number;
}

export interface DerivedEvaluation {
  readonly value: number | string | null;
  readonly formatted: string;
  readonly missingSources: readonly string[];
  readonly status: 'ok' | 'missing' | 'invalid';
}

export type FilterScope = 'all' | 'per-source';
export type FilterOperator = 'equals' | 'contains' | 'gt' | 'gte' | 'lt' | 'lte' | 'between' | 'in-set';

export interface FilterRule {
  readonly id: string;
  readonly source: string;
  readonly operator: FilterOperator;
  readonly value: string;
  readonly valueHigh?: string;
  readonly enabled: boolean;
}

export interface FilterConfig {
  readonly scope: FilterScope;
  readonly rules: readonly FilterRule[];
}

export interface FilterItem {
  readonly id: string;
  readonly source?: string;
  readonly label: string;
  readonly values: TelemetryReadingMap;
}

export interface FilterEvaluation<T extends FilterItem = FilterItem> {
  readonly matched: readonly T[];
  readonly excluded: readonly T[];
}

function toFiniteNumber(v: TelemetryReadingValue): number | null {
  if (v === null || v === undefined || v === '') return null;
  if (typeof v === 'number') return Number.isFinite(v) ? v : null;
  if (typeof v === 'boolean') return v ? 1 : 0;
  const parsed = Number(v);
  return Number.isFinite(parsed) ? parsed : null;
}

export function evaluateCriterion(criterion: ConditionCriterion, readings: TelemetryReadingMap): { matched: boolean; missing: boolean } {
  const raw = readings[criterion.source];
  const isPresent = raw !== null && raw !== undefined && !(typeof raw === 'number' && !Number.isFinite(raw));

  if (criterion.operator === 'defined') {
    return { matched: isPresent, missing: false };
  }
  if (!isPresent) {
    return { matched: false, missing: true };
  }

  const numRaw = toFiniteNumber(raw);
  const numTarget = toFiniteNumber(criterion.value);

  switch (criterion.operator) {
    case '==':
      if (numRaw !== null && numTarget !== null) return { matched: numRaw === numTarget, missing: false };
      return { matched: String(raw) === String(criterion.value ?? ''), missing: false };
    case '!=':
      if (numRaw !== null && numTarget !== null) return { matched: numRaw !== numTarget, missing: false };
      return { matched: String(raw) !== String(criterion.value ?? ''), missing: false };
    case '>':
      return { matched: numRaw !== null && numTarget !== null && numRaw > numTarget, missing: false };
    case '>=':
      return { matched: numRaw !== null && numTarget !== null && numRaw >= numTarget, missing: false };
    case '<':
      return { matched: numRaw !== null && numTarget !== null && numRaw < numTarget, missing: false };
    case '<=':
      return { matched: numRaw !== null && numTarget !== null && numRaw <= numTarget, missing: false };
    case 'between': {
      const high = toFiniteNumber(criterion.valueHigh);
      return {
        matched: numRaw !== null && numTarget !== null && high !== null && numRaw >= numTarget && numRaw <= high,
        missing: false,
      };
    }
    case 'contains':
      return {
        matched: String(raw).toLowerCase().includes(String(criterion.value ?? '').toLowerCase()),
        missing: false,
      };
  }
}

export function evaluateConditionSet(set: ConditionSet, readings: TelemetryReadingMap): ConditionEvaluation {
  const missingSet = new Set<string>();

  for (const rule of set.conditions) {
    if (rule.criteria.length === 0) continue;
    const results = rule.criteria.map((c) => {
      const res = evaluateCriterion(c, readings);
      if (res.missing) missingSet.add(c.source);
      return res.matched;
    });

    let matched = false;
    if (rule.trigger === 'any') {
      matched = results.some(Boolean);
    } else if (rule.trigger === 'all') {
      matched = results.every(Boolean);
    } else {
      matched = results.every((r) => !r);
    }

    if (matched) {
      return {
        matchedRuleId: rule.id,
        matchedRuleName: rule.name,
        output: rule.output,
        tone: rule.tone,
        isDefault: false,
        missingSources: [...missingSet],
      };
    }
  }

  return {
    matchedRuleId: null,
    matchedRuleName: 'Default',
    output: set.defaultOutput,
    tone: set.defaultTone,
    isDefault: true,
    missingSources: [...missingSet],
  };
}

export function evaluateDerived(
  spec: DerivedSpec,
  readings: TelemetryReadingMap,
  conditionSet: ConditionSet | null = null,
): DerivedEvaluation {
  if (spec.operation === 'condition') {
    if (!conditionSet) {
      return { value: null, formatted: '—', missingSources: [], status: 'missing' };
    }
    const evalRes = evaluateConditionSet(conditionSet, readings);
    return {
      value: evalRes.output,
      formatted: evalRes.output,
      missingSources: evalRes.missingSources,
      status: evalRes.missingSources.length > 0 && evalRes.isDefault ? 'missing' : 'ok',
    };
  }

  const missing: string[] = [];
  const nums: number[] = [];
  for (const src of spec.sources) {
    const n = toFiniteNumber(readings[src]);
    if (n === null) {
      missing.push(src);
    } else {
      nums.push(n);
    }
  }

  if (missing.length > 0 || nums.length === 0) {
    return { value: null, formatted: '—', missingSources: missing, status: 'missing' };
  }

  let computedVal: number;
  switch (spec.operation) {
    case 'add':
      computedVal = nums.reduce((a, b) => a + b, 0);
      break;
    case 'subtract':
      computedVal = nums.slice(1).reduce((a, b) => a - b, nums[0]);
      break;
    case 'multiply':
      computedVal = nums.reduce((a, b) => a * b, 1);
      break;
    case 'divide':
      if (nums.slice(1).some((n) => n === 0)) {
        return { value: null, formatted: '—', missingSources: [], status: 'invalid' };
      }
      computedVal = nums.slice(1).reduce((a, b) => a / b, nums[0]);
      break;
    case 'avg':
      computedVal = nums.reduce((a, b) => a + b, 0) / nums.length;
      break;
    case 'min':
      computedVal = Math.min(...nums);
      break;
    case 'max':
      computedVal = Math.max(...nums);
      break;
  }

  if (!Number.isFinite(computedVal)) {
    return { value: null, formatted: '—', missingSources: [], status: 'invalid' };
  }

  const precision = spec.precision ?? 2;
  const formatted = precision === 0 ? String(Math.round(computedVal)) : computedVal.toFixed(precision);
  return {
    value: computedVal,
    formatted: spec.unit ? `${formatted} ${spec.unit}` : formatted,
    missingSources: [],
    status: 'ok',
  };
}

function matchesFilterRule(rule: FilterRule, item: FilterItem): boolean {
  const raw = item.values[rule.source];
  if (raw === null || raw === undefined) return false;

  const numRaw = toFiniteNumber(raw);
  const numTarget = toFiniteNumber(rule.value);

  switch (rule.operator) {
    case 'equals':
      return numRaw !== null && numTarget !== null ? numRaw === numTarget : String(raw) === rule.value;
    case 'contains':
      return String(raw).toLowerCase().includes(rule.value.toLowerCase());
    case 'gt':
      return numRaw !== null && numTarget !== null && numRaw > numTarget;
    case 'gte':
      return numRaw !== null && numTarget !== null && numRaw >= numTarget;
    case 'lt':
      return numRaw !== null && numTarget !== null && numRaw < numTarget;
    case 'lte':
      return numRaw !== null && numTarget !== null && numRaw <= numTarget;
    case 'between': {
      const high = toFiniteNumber(rule.valueHigh);
      return numRaw !== null && numTarget !== null && high !== null && numRaw >= numTarget && numRaw <= high;
    }
    case 'in-set': {
      const set = rule.value
        .split(',')
        .map((s) => s.trim().toLowerCase())
        .filter(Boolean);
      return set.includes(String(raw).toLowerCase());
    }
  }
}

export function evaluateFilterRules<T extends FilterItem>(
  config: FilterConfig,
  items: readonly T[],
): FilterEvaluation<T> {
  const activeRules = config.rules.filter((r) => r.enabled);
  if (activeRules.length === 0) {
    return { matched: items, excluded: [] };
  }

  const matched: T[] = [];
  const excluded: T[] = [];

  for (const item of items) {
    const applicable =
      config.scope === 'per-source' && item.source
        ? activeRules.filter((r) => r.source === item.source)
        : activeRules;
    const ok = applicable.every((r) => matchesFilterRule(r, item));
    if (ok) matched.push(item);
    else excluded.push(item);
  }

  return { matched, excluded };
}

export function toneLabel(tone: ConditionTone): string {
  switch (tone) {
    case 'success':
      return 'Nominal';
    case 'info':
      return 'Info';
    case 'warning':
      return 'Warning';
    case 'danger':
      return 'Critical';
    default:
      return 'Neutral';
  }
}
