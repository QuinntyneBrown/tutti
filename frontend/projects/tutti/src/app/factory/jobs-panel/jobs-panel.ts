import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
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
import { JOB_KINDS, countsOf, jobRowOf, matches, type StatusFilter } from '../../core/job-view';
import { JobsStore } from '../../core/jobs-store';
import { NewJobDialogState } from '../../core/new-job-dialog-state';
import { NodeInfoStore } from '../../core/node-info';

/**
 * The Jobs panel (L2-036, MP jobs list): status tabs with counts, search and kind filter over
 * the library job list; loading, empty, no-results and error states. Filters run on the 200
 * newest jobs the store holds; paging (Show more) comes with issue 024.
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
  private readonly router = inject(Router);
  private readonly newJob = inject(NewJobDialogState);

  protected readonly status = signal<string>('all');
  protected readonly kind = signal('all');
  protected readonly query = signal('');

  protected readonly kinds: SelectOption[] = [
    { value: 'all', label: 'all kinds' },
    ...JOB_KINDS.map((k) => ({ value: k })),
  ];
  protected readonly loading = computed(() => this.jobs.state() === 'idle' || this.jobs.state() === 'loading');

  protected readonly tabs = computed<StatusTab[]>(() => {
    const counts = this.loading() ? null : countsOf(this.jobs.items());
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
    const names = { selfId: node?.nodeId ?? null, selfName: node?.name ?? null };
    const titles = new Map(items.map((j) => [j.jobId, j.title]));
    const filter = { status: this.status() as StatusFilter, kind: this.kind(), query: this.query() };
    const now = this.clock.now();
    return items.filter((j) => matches(j, filter)).map((j) => jobRowOf(j, { names, now, titles }));
  });

  protected open(row: JobRow): void {
    void this.router.navigate(['/jobs', row.id]);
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
