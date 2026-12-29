import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivityFeed, EmptyState, Panel, Select, Skeleton } from '@tutti/components';
import { Clock } from '../../core/clock';
import { activityOf, boardComputers, clockTime, namesOf } from '../../core/job-view';
import { PeersStore } from '../../core/peers-store';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';

/**
 * The Activity panel (L2-036 AC6, MP ActivityRow feed): the newest events the jobs history
 * holds, with the clock in the head. TODO(issue 032): joins, leaves and pauses come with presence.
 */
@Component({
  selector: 'app-activity-panel',
  imports: [Panel, ActivityFeed, EmptyState, Select, Skeleton],
  templateUrl: './activity-panel.html',
  styleUrl: './activity-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivityPanel {
  protected readonly jobs = inject(JobsStore);
  private readonly node = inject(NodeInfoStore);
  private readonly clock = inject(Clock);
  private readonly peers = inject(PeersStore);

  protected readonly time = computed(() => clockTime(this.clock.now(), true));
  protected readonly loading = computed(() => this.jobs.state() === 'idle' || this.jobs.state() === 'loading');
  protected readonly computer = signal('self');
  protected readonly options = computed(() => {
    const node = this.node.node();
    const peers = boardComputers(node, this.peers.peers(), this.peers.names(), this.jobs.items())
      .filter(c => c.id !== node?.nodeId)
      .map(c => ({ value: c.id, label: c.name }));
    const selected = this.computer();
    if (selected !== 'self' && selected !== 'all' && !peers.some(p => p.value === selected)) {
      peers.push({ value: selected, label: `node ${selected.slice(0, 8)}` });
    }
    return [{ value: 'self', label: 'This computer' }, { value: 'all', label: 'All computers' }, ...peers];
  });

  protected readonly items = computed(() => {
    const node = this.node.node();
    const scope = this.computer();
    const id = scope === 'self' ? node?.nodeId : scope;
    const jobs = this.jobs.items();
    return activityOf(scope === 'all' ? jobs : jobs.filter(j => id && j.node === id), namesOf(node, this.peers.names()));
  });
}
