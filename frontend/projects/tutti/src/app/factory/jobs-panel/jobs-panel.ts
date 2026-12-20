import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import {
  Button,
  EmptyState,
  Icon,
  JobList,
  Panel,
  Select,
  Skeleton,
  StatusTabs,
  TextField,
  type JobRow,
  type SelectOption,
  type StatusTab,
} from '@tutti/components';
import { Clock } from '../../core/clock';
import { JOB_KINDS, countsOf, jobRowOf, matches, namesOf, statusFilterOf, type StatusFilter } from '../../core/job-view';
import { PeersStore } from '../../core/peers-store';
import type { JobSummary } from '../../core/jobs-store';
import { JobsStore } from '../../core/jobs-store';
import { NewJobDialogState } from '../../core/new-job-dialog-state';
import { NodeInfoStore } from '../../core/node-info';

const ORDER: readonly StatusFilter[] = ['blocked', 'queued', 'running', 'done'];
const STATUSES = new Set<string>(['all', ...ORDER]);

/** Blocked, Queued, Running, Done; newest first within each (L2-036). */
function byBoard(a: JobSummary, b: JobSummary): number {
  return ORDER.indexOf(statusFilterOf(a.status)) - ORDER.indexOf(statusFilterOf(b.status)) || b.createdAt.localeCompare(a.createdAt);
}

/**
 * The Jobs panel (L2-036, MP jobs list): status tabs with counts, search and kind filter over
 * the library job list, kept in the URL (`?status=&kind=&q=`) so a reload or a link keeps them;
 * loading, empty, no-results and error states. Every active job is loaded; done jobs come 50 at
 * a time with Show more, and the Done tab counts the server total (AC3). Long lists are
 * virtualized by the library job list (L2-052). A row opens /jobs/:id (L2-038).
 */
@Component({
  selector: 'app-jobs-panel',
  imports: [Panel, StatusTabs, TextField, Select, JobList, EmptyState, Skeleton, Button, Icon],
  templateUrl: './jobs-panel.html',
  styleUrl: './jobs-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobsPanel {
  protected readonly jobs = inject(JobsStore);
  private readonly node = inject(NodeInfoStore);
  private readonly clock = inject(Clock);
  private readonly peers = inject(PeersStore);
  private readonly router = inject(Router);
  private readonly newJob = inject(NewJobDialogState);
  private readonly params = inject(ActivatedRoute).snapshot.queryParamMap;

  protected readonly status = signal<string>(asStatus(this.params.get('status')));
  protected readonly kind = signal(this.params.get('kind') ?? 'all');
  protected readonly query = signal(this.params.get('q') ?? '');

  protected readonly kinds: SelectOption[] = [
    { value: 'all', label: 'all kinds' },
    ...JOB_KINDS.map((k) => ({ value: k })),
  ];
  protected readonly loading = computed(() => this.jobs.state() === 'idle' || this.jobs.state() === 'loading');

  protected readonly tabs = computed<StatusTab[]>(() => {
    const counts = this.loading() ? null : countsOf(this.jobs.items());
    if (counts) counts.done = Math.max(counts.done, this.jobs.doneTotal());
    const tab = (id: StatusFilter, label: string): StatusTab => ({
      id,
      label,
      count: id === 'all' ? null : (counts?.[id] ?? null),
      controls: 'jobs-list',
    });
    return [tab('all', 'All'), tab('blocked', 'Blocked'), tab('queued', 'Queued'), tab('running', 'Running'), tab('done', 'Done')];
  });

  protected readonly rows = computed<JobRow[]>(() => {
    const items = this.jobs.items();
    const node = this.node.node();
    const names = namesOf(node, this.peers.names());
    const titles = new Map(items.map((j) => [j.jobId, j.title]));
    const filter = { status: this.status() as StatusFilter, kind: this.kind(), query: this.query() };
    const now = this.clock.now();
    return items
      .filter((j) => matches(j, filter))
      .sort(byBoard)
      .map((j) => jobRowOf(j, { names, now, titles }));
  });

  protected readonly count = computed(() => {
    const n = this.rows().length;
    return `${n} ${n === 1 ? 'job' : 'jobs'}`;
  });
  protected readonly showMore = computed(
    () => this.jobs.hasMoreDone() && (this.status() === 'all' || this.status() === 'done'),
  );
  protected readonly doneLoaded = computed(() => this.jobs.items().filter((j) => statusFilterOf(j.status) === 'done').length);

  constructor() {
    // Filters live in the URL so a reload or a shared link keeps them.
    effect(() => {
      const wanted: Record<string, string | null> = {
        status: this.status() === 'all' ? null : this.status(),
        kind: this.kind() === 'all' ? null : this.kind(),
        q: this.query().trim() || null,
      };
      const current = this.router.parseUrl(this.router.url).queryParamMap;
      if (Object.entries(wanted).every(([key, value]) => current.get(key) === value)) return;
      void this.router.navigate([], { queryParams: wanted, queryParamsHandling: 'merge', replaceUrl: true });
    });
  }

  protected open(row: JobRow): void {
    void this.router.navigate(['/jobs', row.id], { queryParamsHandling: 'preserve' });
  }

  protected clearFilters(): void {
    this.status.set('all');
    this.kind.set('all');
    this.query.set('');
  }

  protected openNewJob(): void {
    this.newJob.open();
  }
}

function asStatus(value: string | null): StatusFilter {
  return value && STATUSES.has(value) ? (value as StatusFilter) : 'all';
}
