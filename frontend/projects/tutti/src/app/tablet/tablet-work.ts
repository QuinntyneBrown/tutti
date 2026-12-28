import { HttpClient } from '@angular/common/http';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { catchError, forkJoin, of } from 'rxjs';
import { Clock } from '../core/clock';
import { JobsStore, type JobSummary } from '../core/jobs-store';
import { jobTemplatesUrl, type JobTemplateSummary } from '../jobs/job-template';
import { templatesUrl, type WorkflowSummary, type WorkflowTemplateSummary } from '../workflows/workflow';
import { byLastRun, named, runRows } from '../workflows/workflow-list';

const DAY = 24 * 60 * 60_000;
const EVERY = 4000;

const newestFirst = (a: JobSummary, b: JobSummary) =>
  Date.parse(b.startedAt ?? b.createdAt) - Date.parse(a.startedAt ?? a.createdAt);

/**
 * What goes on in the factory, as tablet mode counts and lists it (L2-298, L2-301, L2-303). Jobs come
 * from the jobs list, which follows its events. Workflows have no events, so they are read every few
 * seconds while tablet mode is open.
 */
@Injectable({ providedIn: 'root' })
export class TabletWork {
  private readonly http = inject(HttpClient);
  private readonly jobs = inject(JobsStore);
  private readonly now = inject(Clock).now;
  private timer?: ReturnType<typeof setTimeout>;
  private version = 0;
  private readonly runs = signal<readonly WorkflowSummary[]>([]);
  private readonly saved = signal<readonly WorkflowTemplateSummary[]>([]);
  private readonly savedJobTemplates = signal<readonly JobTemplateSummary[]>([]);

  readonly workflowsState = signal<'loading' | 'ready' | 'error'>('loading');
  readonly jobsState = computed(() => (this.jobs.state() === 'idle' ? 'loading' : this.jobs.state()));
  readonly rows = computed(() => runRows(this.runs()));
  readonly needsYou = computed(() => this.rows().filter((run) => run.needsYou));
  readonly runningRuns = computed(() => this.rows().filter((run) => !run.needsYou && (run.hasPendingWork || run.status === 'Running' || run.status === 'Queued')));
  readonly recentRuns = computed(() => this.rows().filter((run) => !run.hasPendingWork && run.status !== 'Running' && run.status !== 'Queued'));
  readonly templates = computed(() => byLastRun(this.saved().map((row) => ({ ...row, ...named(row.title) }))));
  readonly jobTemplates = this.savedJobTemplates.asReadonly();
  /** The job that started last is first. */
  readonly running = computed(() => this.jobs.activeItems().filter((job) => job.status === 'Running').sort(newestFirst));
  readonly waiting = computed(() => this.jobs.activeItems().filter((job) => job.status !== 'Running'));
  readonly failedToday = computed(
    () => this.jobs.failedItems().filter((job) => this.now() - Date.parse(job.completedAt ?? job.createdAt) < DAY).length,
  );
  /** The jobs that the owner looked at last, to go back to. */
  readonly jobsShow = signal<string | null>(null);

  constructor() {
    // Count every failure of the day, however many pages they fill.
    effect(() => {
      const failed = this.jobs.failedItems();
      if (this.jobs.hasMoreFailed() && untracked(this.failedToday) === failed.length) untracked(() => this.jobs.loadMoreFailed());
    });
  }

  start(): void {
    if (this.jobs.state() === 'idle') this.jobs.load();
    this.poll();
  }

  stop(): void {
    clearTimeout(this.timer);
    this.version++;
  }

  /** Reads what couldn't be read again. */
  retry(): void {
    if (this.jobs.state() === 'error') this.jobs.load();
    if (this.workflowsState() === 'error') this.workflowsState.set('loading');
    this.poll();
  }

  poll(): void {
    clearTimeout(this.timer);
    const version = ++this.version;
    forkJoin([
      this.http.get<WorkflowSummary[]>('/api/workflows'),
      this.http.get<WorkflowTemplateSummary[]>(templatesUrl),
      this.http.get<JobTemplateSummary[]>(jobTemplatesUrl).pipe(catchError(() => of([] as JobTemplateSummary[]))),
    ])
      .pipe(catchError(() => of(null)))
      .subscribe((lists) => {
        if (version !== this.version) return;
        if (lists) {
          this.runs.set(lists[0]);
          this.saved.set(lists[1]);
          this.savedJobTemplates.set(lists[2]);
          // The node answers again, so the jobs can be read too.
          if (this.jobs.state() === 'error') this.jobs.load();
        }
        this.workflowsState.set(lists ? 'ready' : 'error');
        this.timer = setTimeout(() => this.poll(), EVERY);
      });
  }
}
