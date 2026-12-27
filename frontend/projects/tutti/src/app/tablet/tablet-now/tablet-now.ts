import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button, Icon, Skeleton, TouchCard, TouchCount } from '@tutti/components';
import { Clock } from '../../core/clock';
import { namesOf } from '../../core/job-view';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import { jobDetail, runDetail, runLook } from '../tablet-view';
import { TabletWork } from '../tablet-work';

const MOST = 4;

/** Whether the owner has to do anything, in one sentence, and the way there in one tap (L2-298). */
@Component({
  selector: 'app-tablet-now',
  imports: [Button, Icon, RouterLink, Skeleton, TouchCard, TouchCount],
  templateUrl: './tablet-now.html',
  styleUrl: './tablet-now.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletNow {
  protected readonly work = inject(TabletWork);
  private readonly node = inject(NodeInfoStore);
  private readonly peers = inject(PeersStore);
  private readonly now = inject(Clock).now;
  protected readonly look = runLook;

  /** What can't be read, for the heading; the rest of the page still shows. */
  protected readonly unread = computed(() => {
    const what = [this.work.jobsState() === 'error' && 'jobs', this.work.workflowsState() === 'error' && 'workflows'];
    return what.filter(Boolean).join(' and ');
  });
  protected readonly loading = computed(() => this.work.jobsState() === 'loading' || this.work.workflowsState() === 'loading');
  protected readonly title = computed(() => {
    if (this.unread()) return `Couldn’t load your ${this.unread()}`;
    if (this.loading()) return 'Looking what needs you…';
    const count = this.work.needsYou().length;
    return count ? `${count} ${count === 1 ? 'thing needs' : 'things need'} you` : 'Nothing needs you';
  });
  protected readonly needs = computed(() =>
    this.work.needsYou().map((run) => ({ run, look: runLook(run.status), detail: runDetail(run, this.now()) })),
  );
  protected readonly running = computed(() => {
    const names = namesOf(this.node.node(), this.peers.names());
    return this.work.running().slice(0, MOST).map((job) => ({ job, detail: jobDetail(job, names, this.now()) }));
  });
  protected readonly more = computed(() => Math.max(0, this.work.running().length - MOST));
}
