import { EvaluationProgress } from '../../jobs/evaluation-progress/evaluation-progress';
import { lifecycle } from '@tutti/components';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Button, Icon, InlineMessage, OutputLog, Skeleton } from '@tutti/components';
import { Clock } from '../../core/clock';
import { clockTime, computerName, namesOf, outputLineTone, timer } from '../../core/job-view';
import { JobDetailStore } from '../../core/job-detail-store';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import { CancelJobDialog } from '../../jobs/cancel-job-dialog/cancel-job-dialog';
import { ReadAloud } from '../read-aloud';
import { jobLook } from '../tablet-view';
import { TabletWork } from '../tablet-work';

const LAST_LINES = 6;

/** One job: how it is doing, what happened in words, and cancelling or trying it again (L2-299). */
@Component({
  selector: 'app-tablet-job',
  imports: [EvaluationProgress, Button, CancelJobDialog, Icon, InlineMessage, OutputLog, RouterLink, Skeleton],
  templateUrl: './tablet-job.html',
  styleUrl: './tablet-job.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletJob {
  protected readonly lifecycle = lifecycle;
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly jobs = inject(JobsStore);
  private readonly node = inject(NodeInfoStore);
  private readonly peers = inject(PeersStore);
  private readonly now = inject(Clock).now;
  protected readonly store = inject(JobDetailStore);
  protected readonly voice = inject(ReadAloud);

  readonly id = input.required<string>();
  protected readonly back = inject(TabletWork).jobsShow;
  protected readonly job = this.store.job;
  protected readonly cancelling = signal(false);
  protected readonly retrying = signal(false);
  protected readonly retryFailed = signal(false);
  protected readonly everything = signal(false);

  protected readonly title = computed(() => {
    switch (this.store.state()) {
      case 'not-found':
        return 'Job not found';
      case 'error':
        return 'Couldn’t load the job';
      default:
        return this.job()?.draft.title ?? 'Loading the job…';
    }
  });
  protected readonly look = computed(() => jobLook(this.job()?.status ?? 'Queued'));
  protected readonly computer = computed(() => computerName(this.job()?.node, namesOf(this.node.node(), this.peers.names())));
  protected readonly time = computed(() => {
    const job = this.job();
    if (!job?.startedAt) return '';
    return timer((job.completedAt ? Date.parse(job.completedAt) : this.now()) - Date.parse(job.startedAt));
  });
  protected readonly active = computed(() => ['Blocked', 'Queued', 'Running'].includes(this.job()?.status ?? ''));
  protected readonly canRetry = computed(() => ['Failed', 'Cancelled'].includes(this.job()?.status ?? ''));
  /** The answer or the reason, in words. A job that goes on says why it waits. */
  protected readonly happened = computed(() => {
    const job = this.job();
    if (!job) return '';
    if (job.status === 'Queued') return job.waiting?.message ?? 'It waits for a computer.';
    if (job.status === 'Blocked') return 'It waits for other jobs.';
    if (job.status === 'Running') return '';
    const answer = typeof job.result?.output === 'string' ? job.result.output : '';
    const reason = job.reason && job.reason !== job.result?.summary ? `Reason: ${job.reason}.` : '';
    return [answer.trim() || job.result?.summary, reason].filter(Boolean).join('\n');
  });
  protected readonly waiting = computed(() =>
    this.jobs.activeItems().filter((job) => job.status === 'Blocked' && job.dependsOn.includes(this.id())).map((job) => job.title),
  );
  protected readonly lines = computed(() =>
    this.store.output().map((line) => ({ time: clockTime(line.at), text: line.text, tone: outputLineTone(line.text) })),
  );
  protected readonly last = computed(() =>
    this.store.output().filter((line) => line.text.trim()).slice(-LAST_LINES).map((line) => line.text).join('\n'),
  );

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => {
        this.voice.stop();
        this.everything.set(false);
        this.retryFailed.set(false);
        this.store.open(id);
      });
    });
    this.destroy.onDestroy(() => {
      this.voice.stop();
      this.store.close();
    });
  }

  protected read(): void {
    if (this.voice.reading()) this.voice.stop();
    else this.voice.start(this.happened());
  }

  protected cancelled(): void {
    this.store.reload();
    this.jobs.load();
  }

  protected retry(): void {
    if (this.retrying()) return;
    this.retrying.set(true);
    this.retryFailed.set(false);
    this.http
      .post<{ jobId: string }>(`/api/jobs/${encodeURIComponent(this.id())}/retry`, null)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: ({ jobId }) => {
          this.retrying.set(false);
          void this.router.navigate(['/tablet/jobs', jobId]);
        },
        error: () => {
          this.retrying.set(false);
          this.retryFailed.set(true);
        },
      });
  }
}
