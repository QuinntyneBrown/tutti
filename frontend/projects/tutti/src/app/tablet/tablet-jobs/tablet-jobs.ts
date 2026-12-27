import { ChangeDetectionStrategy, Component, computed, effect, inject, input, linkedSignal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Button, Icon, SegmentedControl, Skeleton, TouchCard, type SegmentedValue } from '@tutti/components';
import { Clock } from '../../core/clock';
import { namesOf } from '../../core/job-view';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import { jobDetail, jobLook } from '../tablet-view';
import { TabletWork } from '../tablet-work';

const STEP = 8;
const EMPTY = {
  running: 'No job is running.',
  waiting: 'No job is waiting.',
  failed: 'No job failed.',
  done: 'No job is done yet.',
};
type Show = keyof typeof EMPTY;

/** The jobs by what they are doing, as large cards, a few at a time (L2-299 AC1). */
@Component({
  selector: 'app-tablet-jobs',
  imports: [Button, Icon, RouterLink, SegmentedControl, Skeleton, TouchCard],
  templateUrl: './tablet-jobs.html',
  styleUrl: './tablet-jobs.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletJobs {
  private readonly router = inject(Router);
  private readonly jobs = inject(JobsStore);
  protected readonly work = inject(TabletWork);
  private readonly node = inject(NodeInfoStore);
  private readonly peers = inject(PeersStore);
  private readonly now = inject(Clock).now;

  /** The choice in the address. */
  readonly show = input<string>();
  protected readonly filter = computed<Show>(() => {
    const show = this.show() ?? '';
    return show in EMPTY ? (show as Show) : 'running';
  });
  protected readonly most = linkedSignal({ source: this.filter, computation: () => STEP });
  protected readonly options = computed(() => {
    const done = Math.max(0, this.jobs.doneTotal() - this.jobs.failedTotal());
    return [
      { value: 'running', label: `Running ${this.work.running().length}` },
      { value: 'waiting', label: `Waiting ${this.work.waiting().length}` },
      { value: 'failed', label: `Failed ${this.jobs.failedTotal()}` },
      { value: 'done', label: `Done ${done}` },
    ];
  });
  private readonly all = computed(() => {
    switch (this.filter()) {
      case 'running':
        return this.work.running();
      case 'waiting':
        return this.work.waiting();
      case 'failed':
        return this.jobs.failedItems();
      case 'done':
        return this.jobs.items().filter((job) => job.status === 'Succeeded' || job.status === 'Cancelled');
    }
  });
  protected readonly cards = computed(() => {
    const names = namesOf(this.node.node(), this.peers.names());
    return this.all().slice(0, this.most()).map((job) => ({ job, look: jobLook(job.status), detail: jobDetail(job, names, this.now()) }));
  });
  protected readonly empty = computed(() => EMPTY[this.filter()]);
  protected readonly hasMore = computed(() => this.all().length > this.most() || this.unloaded());
  private readonly unloaded = computed(
    () => (this.filter() === 'done' && this.jobs.hasMoreDone()) || (this.filter() === 'failed' && this.jobs.hasMoreFailed()),
  );

  constructor() {
    effect(() => this.work.jobsShow.set(this.filter()));
  }

  protected choose(show: SegmentedValue | null): void {
    void this.router.navigate(['/tablet/jobs'], { queryParams: { show }, replaceUrl: true });
  }

  protected more(): void {
    this.most.update((most) => most + STEP);
    if (this.all().length >= this.most() || !this.unloaded()) return;
    if (this.filter() === 'done') this.jobs.loadMoreDone();
    else this.jobs.loadMoreFailed();
  }
}
