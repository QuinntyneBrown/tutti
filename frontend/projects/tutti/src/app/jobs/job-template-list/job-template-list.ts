import { ScrollingModule, CdkVirtualScrollViewport } from '@angular/cdk/scrolling';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';
import {
  Button,
  EmptyState,
  Icon,
  IconButton,
  Select,
  Skeleton,
  TextField,
  type SelectOption,
} from '@tutti/components';
import { modelTierLabel } from '../../core/model-tiers';
import type { JobTemplateSummary } from '../job-template';
import {
  hasActiveTemplateFilters,
  type JobTemplateFilterState,
  type ParamFilter,
  type ScopeFilter,
  type TemplateSort,
  type TierFilter,
} from '../job-template-filters';

/**
 * Searchable, filterable, CDK virtual-scrollable master list of saved job templates (L2-319 AC3).
 * Supports 1,000+ items smoothly, keyboard navigation (ArrowUp/ArrowDown/Home/End), and
 * auto-scrolls the active deep-linked item into view via `scrollToIndex()`.
 */
@Component({
  selector: 'app-job-template-list',
  imports: [ScrollingModule, Button, EmptyState, Icon, IconButton, Select, Skeleton, TextField],
  templateUrl: './job-template-list.html',
  styleUrl: './job-template-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobTemplateList {
  readonly items = input.required<readonly JobTemplateSummary[]>();
  readonly totalCount = input(0);
  readonly selectedId = input<string | null>(null);
  readonly loading = input(false);
  readonly error = input(false);
  readonly busy = input(false);
  readonly filters = input.required<JobTemplateFilterState>();

  readonly filtersChange = output<JobTemplateFilterState>();
  readonly selectTemplate = output<JobTemplateSummary>();
  readonly newDraft = output<void>();
  readonly refresh = output<void>();
  readonly uploadFile = output<HTMLInputElement>();
  readonly clearFilters = output<void>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly viewport = viewChild(CdkVirtualScrollViewport);

  protected readonly hasFilters = computed(() => hasActiveTemplateFilters(this.filters()));
  protected readonly trackById = (_: number, item: JobTemplateSummary) => item.id;

  protected readonly paramOptions: SelectOption[] = [
    { value: 'all', label: 'All types' },
    { value: 'parameterized', label: 'Parameterized' },
    { value: 'plain', label: 'Plain' },
  ];

  protected readonly tierOptions: SelectOption[] = [
    { value: 'all', label: 'All tiers' },
    { value: 'default', label: 'Default' },
    { value: 'frontier', label: 'Frontier' },
    { value: 'deep-work', label: 'Deep Work' },
    { value: 'balanced', label: 'Balanced' },
    { value: 'fast', label: 'Fast' },
  ];

  protected readonly scopeOptions: SelectOption[] = [
    { value: 'all', label: 'All scopes' },
    { value: 'shared', label: 'Default' },
    { value: 'local', label: 'Locally' },
    { value: 'external', label: 'Externally' },
  ];

  protected readonly sortOptions: SelectOption[] = [
    { value: 'title-asc', label: 'Title A–Z' },
    { value: 'title-desc', label: 'Title Z–A' },
    { value: 'params-desc', label: 'Most parameters' },
  ];

  constructor() {
    effect(() => {
      const id = this.selectedId();
      const list = this.items();
      const vp = this.viewport();
      if (!id || !vp || typeof vp.elementRef.nativeElement.scrollTo !== 'function') return;
      const idx = list.findIndex((item) => item.id === id);
      if (idx >= 0) vp.scrollToIndex(idx, 'smooth');
    });
  }

  choose(item: JobTemplateSummary): void {
    if (!this.busy()) this.selectTemplate.emit(item);
  }

  protected updateFilter<K extends keyof JobTemplateFilterState>(
    key: K,
    value: JobTemplateFilterState[K],
  ): void {
    this.filtersChange.emit({ ...this.filters(), [key]: value });
  }

  protected onParamsChange(value: string): void {
    this.updateFilter('params', value as ParamFilter);
  }

  protected onTierChange(value: string): void {
    this.updateFilter('tier', value as TierFilter);
  }

  protected onScopeChange(value: string): void {
    this.updateFilter('scope', value as ScopeFilter);
  }

  protected onSortChange(value: string): void {
    this.updateFilter('sort', value as TemplateSort);
  }

  protected onKeydown(event: KeyboardEvent): void {
    const list = this.items();
    if (!list.length) return;
    if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return;
    const buttons = [...this.host.nativeElement.querySelectorAll<HTMLButtonElement>('.job-template-list__row')];
    if (!buttons.length) return;
    const currentIndex = buttons.indexOf(document.activeElement as HTMLButtonElement);
    event.preventDefault();
    if (event.key === 'Home') {
      this.viewport()?.scrollToIndex(0);
      buttons[0]?.focus();
      return;
    }
    if (event.key === 'End') {
      this.viewport()?.scrollToIndex(list.length - 1);
      buttons[buttons.length - 1]?.focus();
      return;
    }
    const delta = event.key === 'ArrowDown' ? 1 : -1;
    const next = currentIndex < 0 ? 0 : Math.max(0, Math.min(buttons.length - 1, currentIndex + delta));
    buttons[next]?.focus();
  }

  protected meta(item: JobTemplateSummary): string {
    const parts: string[] = [
      item.parameterCount
        ? `${item.parameterCount} ${item.parameterCount === 1 ? 'param' : 'params'}`
        : 'plain',
    ];
    if (item.modelTier) parts.push(modelTierLabel(item.modelTier));
    if (item.localOnly) parts.push('locally');
    else if (item.targetComputer) parts.push(item.targetComputer.name);
    else if (item.externalOnly) parts.push('externally');
    return parts.join(' · ');
  }
}
