import { ChangeDetectionStrategy, Component, DOCUMENT, computed, effect, inject, output, signal } from '@angular/core';
import { Clock } from '../../core/clock';
import { JobSummary, JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';
import { ScrollingModule } from '@angular/cdk/scrolling';
import { JobRow } from '../job-row/job-row';
import { COLUMNS, COLUMN_LABEL, Column, KINDS, columnOf } from '../columns';

type StatusFilter = Column | 'all';
const VIRTUAL_FROM = 100;
const ROW_HEIGHT = 57;

/**
 * The Jobs region (L2-036): status tabs with counts, search and kind filters kept in the URL,
 * and one row per job sorted Blocked, Queued, Running, Done, newest first within each.
 */
@Component({
  selector: 'app-job-list',
  imports: [JobRow, ScrollingModule],
  templateUrl: './job-list.html',
  styleUrl: './job-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobList {
  protected readonly store = inject(JobsStore);
  private readonly nodeInfo = inject(NodeInfoStore);
  private readonly clock = inject(Clock);
  private readonly document = inject(DOCUMENT);

  readonly newJob = output<void>();
  readonly openJob = output<string>();

  protected readonly tabs: readonly StatusFilter[] = ['all', ...COLUMNS];
  protected readonly label = (tab: StatusFilter) => (tab === 'all' ? 'All' : COLUMN_LABEL[tab]);
  protected readonly kinds = KINDS;

  private readonly params = new URLSearchParams(this.document.location?.search ?? '');
  protected readonly status = signal<StatusFilter>(asStatus(this.params.get('status')));
  protected readonly kind = signal<string>(this.params.get('kind') ?? 'all');
  protected readonly query = signal<string>(this.params.get('q') ?? '');
  protected readonly now = this.clock.now;

  protected readonly counts = computed(() => {
    const counts: Record<Column, number> = { blocked: 0, queued: 0, running: 0, done: 0 };
    for (const job of this.store.items()) counts[columnOf(job.status)]++;
    counts.done = Math.max(counts.done, this.store.doneTotal());
    return counts;
  });

  protected readonly shown = computed(() => {
    const status = this.status();
    const kind = this.kind();
    const query = this.query().trim().toLowerCase();
    return this.store
      .items()
      .filter((j) => status === 'all' || columnOf(j.status) === status)
      .filter((j) => kind === 'all' || j.kind === kind)
      .filter((j) => !query || j.title.toLowerCase().includes(query))
      .sort((a, b) => COLUMNS.indexOf(columnOf(a.status)) - COLUMNS.indexOf(columnOf(b.status)) || b.createdAt.localeCompare(a.createdAt));
  });

  /** Lists longer than this render through the CDK virtual scroll viewport (L2-052). */
  protected readonly virtualFrom = VIRTUAL_FROM;
  protected readonly rowHeight = ROW_HEIGHT;
  protected readonly showMore = computed(() => this.store.hasMoreDone() && (this.status() === 'all' || this.status() === 'done'));

  protected readonly doneLoaded = computed(() => this.store.items().filter((j) => columnOf(j.status) === 'done').length);
  protected readonly trackJob = (_: number, job: JobSummary) => job.jobId;

  protected readonly filtered = computed(() => this.status() !== 'all' || this.kind() !== 'all' || this.query().trim() !== '');

  constructor() {
    // Filters live in the URL so a reload or a shared link keeps them.
    effect(() => {
      const params = new URLSearchParams(this.document.location.search);
      setParam(params, 'status', this.status(), 'all');
      setParam(params, 'kind', this.kind(), 'all');
      setParam(params, 'q', this.query().trim(), '');
      const search = params.toString();
      const url = `${this.document.location.pathname}${search ? `?${search}` : ''}${this.document.location.hash}`;
      this.document.defaultView?.history.replaceState(this.document.defaultView.history.state, '', url);
    });
  }

  protected computerOf(job: JobSummary): string | null {
    if (!job.node) return null;
    const here = this.nodeInfo.node();
    return here && here.nodeId === job.node ? here.name : `computer ${job.node.slice(0, 8)}`;
  }

  protected clear(): void {
    this.status.set('all');
    this.kind.set('all');
    this.query.set('');
  }

  protected onQuery(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected onKind(event: Event): void {
    this.kind.set((event.target as HTMLSelectElement).value);
  }
}

function asStatus(value: string | null): StatusFilter {
  return value === 'blocked' || value === 'queued' || value === 'running' || value === 'done' ? value : 'all';
}

function setParam(params: URLSearchParams, key: string, value: string, empty: string): void {
  if (value === empty) params.delete(key);
  else params.set(key, value);
}
