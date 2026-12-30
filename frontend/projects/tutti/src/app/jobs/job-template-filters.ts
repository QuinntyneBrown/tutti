import type { ParamMap } from '@angular/router';
import { isModelTier, type ModelTier } from '../core/model-tiers';
import type { JobTemplateSummary } from './job-template';

export type ParamFilter = 'all' | 'parameterized' | 'plain';
export type TierFilter = 'all' | 'default' | ModelTier;
export type ScopeFilter = 'all' | 'shared' | 'local' | 'external';
export type TemplateSort = 'title-asc' | 'title-desc' | 'params-desc';

export interface JobTemplateFilterState {
  readonly query: string;
  readonly params: ParamFilter;
  readonly tier: TierFilter;
  readonly scope: ScopeFilter;
  readonly sort: TemplateSort;
}

export const DEFAULT_TEMPLATE_FILTERS: JobTemplateFilterState = {
  query: '',
  params: 'all',
  tier: 'all',
  scope: 'all',
  sort: 'title-asc',
};

const PARAMS_VALUES = new Set<ParamFilter>(['all', 'parameterized', 'plain']);
const SCOPE_VALUES = new Set<ScopeFilter>(['all', 'shared', 'local', 'external']);
const SORT_VALUES = new Set<TemplateSort>(['title-asc', 'title-desc', 'params-desc']);

export function hasActiveTemplateFilters(state: JobTemplateFilterState): boolean {
  return (
    state.query.trim().length > 0 ||
    state.params !== 'all' ||
    state.tier !== 'all' ||
    state.scope !== 'all' ||
    state.sort !== 'title-asc'
  );
}

export function filterAndSortTemplates(
  items: readonly JobTemplateSummary[],
  state: JobTemplateFilterState,
): JobTemplateSummary[] {
  const q = state.query.trim().toLowerCase();
  const filtered = items.filter((item) => {
    if (q && !item.title.toLowerCase().includes(q)) return false;
    if (state.params === 'parameterized' && item.parameterCount === 0) return false;
    if (state.params === 'plain' && item.parameterCount > 0) return false;
    if (state.tier === 'default' && item.modelTier) return false;
    if (state.tier !== 'all' && state.tier !== 'default' && item.modelTier !== state.tier) return false;
    if (state.scope === 'local' && !item.localOnly) return false;
    if (state.scope === 'external' && !item.externalOnly) return false;
    if (state.scope === 'shared' && (item.localOnly || item.externalOnly)) return false;
    return true;
  });

  const sorted = [...filtered];
  if (state.sort === 'title-desc') {
    sorted.sort((a, b) => b.title.localeCompare(a.title, undefined, { sensitivity: 'base' }) || b.id.localeCompare(a.id));
  } else if (state.sort === 'params-desc') {
    sorted.sort(
      (a, b) =>
        b.parameterCount - a.parameterCount ||
        a.title.localeCompare(b.title, undefined, { sensitivity: 'base' }) ||
        a.id.localeCompare(b.id),
    );
  } else {
    sorted.sort((a, b) => a.title.localeCompare(b.title, undefined, { sensitivity: 'base' }) || a.id.localeCompare(b.id));
  }
  return sorted;
}

export function parseTemplateFilterParams(paramMap: ParamMap): JobTemplateFilterState {
  const rawParams = paramMap.get('params') as ParamFilter | null;
  const rawTier = paramMap.get('tier');
  const rawScope = paramMap.get('scope') as ScopeFilter | null;
  const rawSort = paramMap.get('sort') as TemplateSort | null;

  const tier: TierFilter =
    rawTier === 'default' ? 'default' : rawTier && isModelTier(rawTier) ? rawTier : 'all';

  return {
    query: paramMap.get('q') ?? '',
    params: rawParams && PARAMS_VALUES.has(rawParams) ? rawParams : 'all',
    tier,
    scope: rawScope && SCOPE_VALUES.has(rawScope) ? rawScope : 'all',
    sort: rawSort && SORT_VALUES.has(rawSort) ? rawSort : 'title-asc',
  };
}

export function toTemplateQueryParams(state: JobTemplateFilterState): Record<string, string | null> {
  return {
    q: state.query.trim() || null,
    params: state.params === 'all' ? null : state.params,
    tier: state.tier === 'all' ? null : state.tier,
    scope: state.scope === 'all' ? null : state.scope,
    sort: state.sort === 'title-asc' ? null : state.sort,
  };
}
