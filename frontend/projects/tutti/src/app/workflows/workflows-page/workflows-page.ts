import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  ActivatedRoute,
  NavigationEnd,
  NavigationStart,
  RouterLink,
  Router,
  type ParamMap,
} from '@angular/router';
import {
  Button,
  EmptyState,
  Icon,
  OpenDialogs,
  PageLayout,
  Pagination,
  Select,
  Skeleton,
  StatusTabs,
  Tabs,
  TextField,
  type Sort,
} from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';
import { schedulesUrl, type ScheduleSummary } from '../../scheduling/schedule';
import { loopsUrl, templatesUrl, type WorkflowSchedule, type WorkflowSummary, type WorkflowTemplateSummary } from '../workflow';
import { WorkflowFiles } from '../workflow-files';
import { WorkflowFind } from '../workflow-find/workflow-find';
import { RUN_FILTERS, inFilter, matches, named, runRows, scheduleRows, sorted, type RunFilter } from '../workflow-list';
import { WorkflowOverview } from '../workflow-overview/workflow-overview';
import { WorkflowRunTable } from '../workflow-run-table/workflow-run-table';
import { WorkflowScheduleTable } from '../workflow-schedule-table/workflow-schedule-table';
import { WorkflowScore } from '../workflow-score/workflow-score';
import { WorkflowTemplateTable } from '../workflow-template-table/workflow-template-table';

const PAGE_SIZE = 15;
const REFRESH_MS = 3000;
const TABS = ['overview', 'runs', 'templates', 'schedules', 'unattended'] as const;
type TabId = (typeof TABS)[number];
type ListId = Exclude<TabId, 'overview' | 'unattended'>;

/** What the owner chose. It is kept in the address; defaults are left out of it (L2-293 AC1). */
interface View {
  readonly tab: TabId;
  readonly search: string;
  readonly project: string;
  readonly show: RunFilter;
  readonly sort: Sort;
  readonly page: number;
}

const SORTS: Record<TabId, { readonly keys: readonly string[]; readonly first: Sort }> = {
  overview: { keys: [], first: { key: '', direction: 'asc' } },
  runs: { keys: ['start', 'name', 'status', 'jobs', 'time'], first: { key: 'start', direction: 'desc' } },
  templates: { keys: ['name', 'jobs', 'last'], first: { key: 'name', direction: 'asc' } },
  schedules: { keys: ['next', 'name'], first: { key: 'next', direction: 'asc' } },
  unattended: { keys: [], first: { key: '', direction: 'asc' } },
};

const fresh = (tab: TabId): View => ({ tab, search: '', project: '', show: 'all', sort: SORTS[tab].first, page: 1 });

/** An unknown value in the address becomes the default. */
function read(params: ParamMap): View {
  const tab = TABS.find((id) => id === params.get('tab')) ?? 'overview';
  const { keys, first } = SORTS[tab];
  const key = keys.find((k) => k === params.get('sort')) ?? first.key;
  const direction = params.get('dir');
  return {
    tab,
    search: params.get('q') ?? '',
    project: params.get('project') ?? '',
    show: RUN_FILTERS.find((f) => f.id === params.get('show'))?.id ?? 'all',
    sort: { key, direction: direction === 'asc' || direction === 'desc' ? direction : first.direction },
    page: Math.max(1, Math.trunc(Number(params.get('page'))) || 1),
  };
}

function write(view: View): Record<string, string | number | null> {
  const { first } = SORTS[view.tab];
  return {
    tab: view.tab === 'overview' ? null : view.tab,
    q: view.search.trim() || null,
    project: view.project || null,
    show: view.show === 'all' ? null : view.show,
    sort: view.sort.key === first.key ? null : view.sort.key,
    dir: view.sort.direction === first.direction ? null : view.sort.direction,
    page: view.page > 1 ? view.page : null,
  };
}

/** The Workflows page: an overview, runs, templates and schedules in tables, and unattended work (L2-293 to L2-296). */
@Component({
  selector: 'app-workflows-page',
  providers: [WorkflowFiles],
  imports: [
    RouterLink,
    Button,
    EmptyState,
    Icon,
    PageLayout,
    Pagination,
    Select,
    Skeleton,
    StatusTabs,
    Tabs,
    TextField,
    WorkflowFind,
    WorkflowOverview,
    WorkflowRunTable,
    WorkflowScheduleTable,
    WorkflowScore,
    WorkflowTemplateTable,
  ],
  templateUrl: './workflows-page.html',
  styleUrl: './workflows-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onKeydown($event)' },
})
export class WorkflowsPage {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroy = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly factory = inject(FactoryStore);
  protected readonly files = inject(WorkflowFiles);

  private readonly dialogs = inject(OpenDialogs);
  protected readonly finding = signal(false);
  protected readonly shortcut = /Mac|iPhone|iPad/.test(navigator.platform) ? '⌘K' : 'Ctrl K';

  protected readonly view = signal(read(this.route.snapshot.queryParamMap));

  /** Null until first read. A list that was read stays on screen when a later read fails. */
  private readonly runs = signal<WorkflowSummary[] | null>(null);
  private readonly templates = signal<WorkflowTemplateSummary[] | null>(null);
  private readonly loops = signal<WorkflowSchedule[] | null>(null);
  private readonly planned = signal<ScheduleSummary[] | null>(null);
  protected readonly failed = signal<ReadonlySet<string>>(new Set());
  private refresh?: ReturnType<typeof setTimeout>;

  protected readonly allRuns = computed(() => runRows(this.runs() ?? []));
  protected readonly allTemplates = computed(() =>
    (this.templates() ?? []).map((item) => ({ ...item, ...named(item.title) })),
  );
  protected readonly allSchedules = computed(() => scheduleRows(this.loops() ?? [], this.planned() ?? []));
  protected readonly overview = computed(() => ({
    runs: this.runs() && this.allRuns(),
    templates: this.templates() && this.allTemplates(),
    schedules: (this.loops() && this.planned()) || this.allSchedules().length ? this.allSchedules() : null,
  }));

  protected readonly tabs = computed(() => [
    { id: 'overview', label: 'Overview', controls: 'workflows-panel' },
    { id: 'runs', label: 'Runs', count: this.runs()?.length, controls: 'workflows-panel' },
    { id: 'templates', label: 'Templates', count: this.templates()?.length, controls: 'workflows-panel' },
    {
      id: 'schedules',
      label: 'Schedules',
      count: this.loops() && this.planned() ? this.allSchedules().length : null,
      controls: 'workflows-panel',
    },
    { id: 'unattended', label: 'Unattended work', controls: 'workflows-panel' },
  ]);

  /** The list behind the open tab, and what its messages call it. */
  protected readonly list = computed(() => {
    const lists = {
      runs: { noun: 'runs', ready: this.runs(), all: this.allRuns(), none: 'No runs yet', hint: 'Start a workflow to see it here.' },
      templates: {
        noun: 'templates',
        ready: this.templates(),
        all: this.allTemplates(),
        none: 'No templates yet',
        hint: 'Save a workflow as a template to use it again.',
      },
      schedules: {
        noun: 'schedules',
        // One of the two can fail: show what was read, but never call it empty.
        ready: (this.loops() && this.planned()) || this.allSchedules().length > 0,
        all: this.allSchedules(),
        none: 'Nothing is scheduled',
        hint: 'Add a loop to a workflow, or choose Schedule for later before you run it.',
      },
    };
    const tab = this.view().tab;
    if (tab === 'overview' || tab === 'unattended') return null;
    const failed = tab === 'schedules' ? ['loops', 'planned'] : [tab];
    return { ...lists[tab], failed: failed.some((id) => this.failed().has(id)) };
  });

  protected readonly projects = computed(() => {
    const names = [...new Set((this.list()?.all ?? []).map((row) => row.project).filter(Boolean))].sort((a, b) =>
      a.localeCompare(b),
    );
    const chosen = this.view().project;
    // A project from a copied link stays choosable even when nothing has it any more.
    if (chosen && !names.includes(chosen)) names.push(chosen);
    return names.length ? [{ value: '', label: 'All projects' }, ...names.map((value) => ({ value }))] : [];
  });

  private readonly found = computed(() => this.allRuns().filter((row) => this.fits(row)));
  protected readonly filters = computed(() =>
    RUN_FILTERS.map(({ id, label }) => ({
      id,
      label,
      count: this.found().filter((row) => inFilter(row, id)).length,
      controls: 'workflows-rows',
    })),
  );

  private readonly runList = computed(() =>
    sorted(
      this.found().filter((row) => inFilter(row, this.view().show)),
      this.view().sort,
      (row) => ({ name: row.name, status: row.status, jobs: row.count, time: row.took ?? -1 })[this.view().sort.key] ?? Date.parse(row.createdAt),
    ),
  );
  private readonly templateList = computed(() =>
    sorted(this.allTemplates().filter((row) => this.fits(row)), this.view().sort, (row) =>
      ({ jobs: row.count, last: row.lastRun ? Date.parse(row.lastRun.createdAt) : 0 })[this.view().sort.key] ?? row.name,
    ),
  );
  private readonly scheduleList = computed(() =>
    sorted(this.allSchedules().filter((row) => this.fits(row)), this.view().sort, (row) =>
      this.view().sort.key === 'name' ? row.name : Date.parse(row.nextAt),
    ),
  );
  protected readonly total = computed(
    () =>
      ({ runs: this.runList(), templates: this.templateList(), schedules: this.scheduleList(), overview: [], unattended: [] })[
        this.view().tab
      ].length,
  );
  protected readonly pageCount = computed(() => Math.max(1, Math.ceil(this.total() / PAGE_SIZE)));
  protected readonly page = computed(() => Math.min(this.view().page, this.pageCount()));
  protected readonly from = computed(() => (this.page() - 1) * PAGE_SIZE);
  protected readonly to = computed(() => Math.min(this.from() + PAGE_SIZE, this.total()));
  protected readonly runPage = computed(() => this.runList().slice(this.from(), this.to()));
  protected readonly templatePage = computed(() => this.templateList().slice(this.from(), this.to()));
  protected readonly schedulePage = computed(() => this.scheduleList().slice(this.from(), this.to()));

  constructor() {
    this.load();
    this.destroy.onDestroy(() => clearTimeout(this.refresh));
    // The page writes the address itself, so only the browser's Back and Forward are read back.
    let back = false;
    this.router.events.pipe(takeUntilDestroyed()).subscribe((event) => {
      if (event instanceof NavigationStart) back = event.navigationTrigger === 'popstate';
      else if (event instanceof NavigationEnd && back)
        this.view.set(read(this.router.parseUrl(event.urlAfterRedirects).queryParamMap));
    });
  }

  protected set(change: Partial<View>): void {
    this.view.update((view) => ({ ...view, page: 1, ...change }));
    this.remember(true);
  }

  protected open(tab: string): void {
    if (tab === this.view().tab) return;
    this.view.set(fresh(tab as TabId));
    this.remember(false);
  }

  /** Opens a tab from a section of the overview, and says where the owner is now. */
  protected go(to: 'runs' | 'needs' | 'templates' | 'schedules'): void {
    const tab = to === 'needs' ? 'runs' : to;
    this.view.set({ ...fresh(tab), show: to === 'needs' ? 'needs' : 'all' });
    this.remember(false);
    this.focus('#workflows-' + tab);
  }

  protected find(): void {
    this.files.error.set('');
    this.finding.set(true);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key.toLowerCase() !== 'k' || !(event.metaKey || event.ctrlKey) || event.shiftKey || event.altKey) return;
    if (this.dialogs.any()) return;
    event.preventDefault();
    this.find();
  }

  protected dismissed(id: string): void {
    this.runs.update((runs) => runs?.map((run) => (run.id === id ? { ...run, dismissed: true } : run)) ?? null);
  }

  protected show(filter: string): void {
    this.set({ show: filter as RunFilter });
  }

  protected clear(): void {
    this.set({ search: '', project: '', show: 'all' });
    this.focus('input[type=search]');
  }

  private remember(replaceUrl: boolean): void {
    void this.router.navigate([], { relativeTo: this.route, queryParams: write(this.view()), replaceUrl });
  }

  private fits(row: { name: string; project: string }): boolean {
    return matches(row, this.view().search, this.view().project);
  }

  protected load(): void {
    this.read('templates', templatesUrl, this.templates);
    this.poll();
  }

  /** Reads what changes while work goes on, again and again while anything is active. */
  private poll(): void {
    clearTimeout(this.refresh);
    let left = 3;
    const done = () => {
      if (--left || !this.active()) return;
      this.refresh = setTimeout(() => this.poll(), REFRESH_MS);
    };
    this.read('runs', '/api/workflows', this.runs, done);
    this.read('loops', loopsUrl, this.loops, done);
    this.read('planned', schedulesUrl, this.planned, done);
  }

  private active(): boolean {
    return (
      this.allSchedules().length > 0 ||
      (this.runs() ?? []).some(
        (run) =>
          run.hasPendingWork ||
          run.hasPauses ||
          ['Running', 'Queued', 'Needs review', 'Paused'].includes(run.status),
      )
    );
  }

  private read<T>(
    id: ListId | 'loops' | 'planned',
    url: string,
    into: { set(value: T[]): void },
    done?: () => void,
  ): void {
    this.http
      .get<T[]>(url)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (items) => {
          into.set(items);
          this.mark(id, false);
          done?.();
        },
        error: () => {
          this.mark(id, true);
          done?.();
        },
      });
  }

  private mark(id: string, failed: boolean): void {
    if (this.failed().has(id) === failed) return;
    this.failed.update((ids) => new Set(failed ? [...ids, id] : [...ids].filter((other) => other !== id)));
  }

  protected reloadTemplates(): void {
    this.read('templates', templatesUrl, this.templates);
  }

  protected deleted(id: string): void {
    this.templates.update((items) => items?.filter((item) => item.id !== id) ?? null);
    this.focus('#workflows-panel');
  }

  protected stopped(id: string): void {
    this.loops.update((items) => items?.filter((item) => item.id !== id) ?? null);
    this.planned.update((items) => items?.filter((item) => item.id !== id) ?? null);
    this.focus('#workflows-panel');
  }

  /** The row that had focus is gone, so say where the owner is now. */
  private focus(selector: string): void {
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus({ preventScroll: true }),
      { injector: this.injector },
    );
  }

  protected back(event: MouseEvent): void {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    void this.router.navigateByUrl('/jobs');
  }
}
