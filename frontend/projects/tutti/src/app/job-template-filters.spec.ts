import { convertToParamMap } from '@angular/router';
import type { JobTemplateSummary } from './jobs/job-template';
import {
  DEFAULT_TEMPLATE_FILTERS,
  filterAndSortTemplates,
  hasActiveTemplateFilters,
  parseTemplateFilterParams,
  toTemplateQueryParams,
} from './jobs/job-template-filters';

const ITEMS: JobTemplateSummary[] = [
  { id: '1', title: 'Alpha release', parameterCount: 2, revision: 1, modelTier: 'frontier', localOnly: false },
  { id: '2', title: 'Beta audit', parameterCount: 0, revision: 1, modelTier: 'fast', localOnly: true },
  { id: '3', title: 'Gamma fix', parameterCount: 3, revision: 2, localOnly: false },
  { id: '4', title: 'Delta review', parameterCount: 1, revision: 1, modelTier: 'frontier', localOnly: true },
  { id: '5', title: 'Epsilon build', parameterCount: 1, revision: 1, modelTier: 'balanced', externalOnly: true },
];

describe('job-template-filters', () => {
  it('filters by query, parameters, model tier, and scope', () => {
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, query: 'beta' }).map((i) => i.id)).toEqual(['2']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, params: 'parameterized' }).map((i) => i.id)).toEqual(['1', '4', '5', '3']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, params: 'plain' }).map((i) => i.id)).toEqual(['2']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, tier: 'frontier' }).map((i) => i.id)).toEqual(['1', '4']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, tier: 'default' }).map((i) => i.id)).toEqual(['3']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, scope: 'local' }).map((i) => i.id)).toEqual(['2', '4']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, scope: 'external' }).map((i) => i.id)).toEqual(['5']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, scope: 'shared' }).map((i) => i.id)).toEqual(['1', '3']);
  });

  it('sorts by title ascending, title descending, and parameter count descending', () => {
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, sort: 'title-asc' }).map((i) => i.id)).toEqual(['1', '2', '4', '5', '3']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, sort: 'title-desc' }).map((i) => i.id)).toEqual(['3', '5', '4', '2', '1']);
    expect(filterAndSortTemplates(ITEMS, { ...DEFAULT_TEMPLATE_FILTERS, sort: 'params-desc' }).map((i) => i.id)).toEqual(['3', '1', '4', '5', '2']);
  });

  it('round-trips filter state through URL query params omitting defaults', () => {
    const custom = { query: 'release', params: 'parameterized' as const, tier: 'frontier' as const, scope: 'local' as const, sort: 'params-desc' as const };
    expect(hasActiveTemplateFilters(DEFAULT_TEMPLATE_FILTERS)).toBe(false);
    expect(hasActiveTemplateFilters(custom)).toBe(true);
    expect(toTemplateQueryParams(DEFAULT_TEMPLATE_FILTERS)).toEqual({
      q: null,
      params: null,
      tier: null,
      scope: null,
      sort: null,
    });
    const queryParams = toTemplateQueryParams(custom);
    expect(queryParams).toEqual({
      q: 'release',
      params: 'parameterized',
      tier: 'frontier',
      scope: 'local',
      sort: 'params-desc',
    });
    expect(parseTemplateFilterParams(convertToParamMap(queryParams))).toEqual(custom);
  });
});
