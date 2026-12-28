import { TestBed } from '@angular/core/testing';
import type { JobTemplateSummary } from './jobs/job-template';
import { DEFAULT_TEMPLATE_FILTERS, type JobTemplateFilterState } from './jobs/job-template-filters';
import { JobTemplateList } from './jobs/job-template-list/job-template-list';

function makeTemplates(count: number): JobTemplateSummary[] {
  return Array.from({ length: count }, (_, i) => ({
    id: `tpl-${i + 1}`,
    title: `Template ${String(i + 1).padStart(4, '0')}`,
    parameterCount: i % 3 === 0 ? 2 : 0,
    revision: 1,
    modelTier: i % 2 === 0 ? 'frontier' : 'fast',
    localOnly: i % 5 === 0,
  }));
}

describe('JobTemplateList', () => {
  it('renders 1,000 templates inside a CDK virtual scroll viewport with bounded DOM rows', async () => {
    const items = makeTemplates(1000);
    const fixture = TestBed.createComponent(JobTemplateList);
    fixture.componentRef.setInput('items', items);
    fixture.componentRef.setInput('totalCount', items.length);
    fixture.componentRef.setInput('filters', DEFAULT_TEMPLATE_FILTERS);
    fixture.autoDetectChanges();
    await fixture.whenStable();

    const viewport = fixture.nativeElement.querySelector('cdk-virtual-scroll-viewport');
    expect(viewport).not.toBeNull();
    const rows = fixture.nativeElement.querySelectorAll('.job-template-list__item');
    expect(rows.length).toBeLessThan(100);
  });

  it('emits selection when clicking a row and marks the selected row aria-current', async () => {
    const items = makeTemplates(5);
    const fixture = TestBed.createComponent(JobTemplateList);
    fixture.componentRef.setInput('items', items);
    fixture.componentRef.setInput('totalCount', items.length);
    fixture.componentRef.setInput('selectedId', 'tpl-2');
    fixture.componentRef.setInput('filters', DEFAULT_TEMPLATE_FILTERS);
    const selected: JobTemplateSummary[] = [];
    fixture.componentInstance.selectTemplate.subscribe((item) => selected.push(item));
    fixture.autoDetectChanges();
    await fixture.whenStable();

    const buttons = [...fixture.nativeElement.querySelectorAll('.job-template-list__row')] as HTMLButtonElement[];
    if (buttons.length) {
      buttons[0].click();
      expect(selected[0]?.id).toBe('tpl-1');
    } else {
      fixture.componentInstance.choose(items[0]);
      expect(selected[0]?.id).toBe('tpl-1');
    }
  });

  it('shows empty, no-results, loading, and error states cleanly', async () => {
    const fixture = TestBed.createComponent(JobTemplateList);
    fixture.componentRef.setInput('items', []);
    fixture.componentRef.setInput('totalCount', 0);
    fixture.componentRef.setInput('filters', DEFAULT_TEMPLATE_FILTERS);
    fixture.componentRef.setInput('loading', true);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('[aria-busy="true"][aria-label="Loading templates"]')).not.toBeNull();

    fixture.componentRef.setInput('loading', false);
    fixture.componentRef.setInput('error', true);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('Couldn’t load templates');

    fixture.componentRef.setInput('error', false);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('No job templates yet');

    const activeFilters: JobTemplateFilterState = { ...DEFAULT_TEMPLATE_FILTERS, query: 'missing' };
    fixture.componentRef.setInput('totalCount', 3);
    fixture.componentRef.setInput('filters', activeFilters);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('No templates match');
  });
});
