import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { ActivityFeed, EmptyState, Panel, Skeleton } from '@tutti/components';
import { Clock } from '../../core/clock';
import { activityOf, clockTime } from '../../core/job-view';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';

/**
 * The Activity panel (L2-036 AC6, MP ActivityRow feed): the newest events the jobs history
 * holds, with the clock in the head. TODO(issue 032): joins, leaves and pauses come with presence.
 */
@Component({
  selector: 'app-activity-panel',
  imports: [Panel, ActivityFeed, EmptyState, Skeleton],
  templateUrl: './activity-panel.html',
  styleUrl: './activity-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivityPanel {
  protected readonly jobs = inject(JobsStore);
  private readonly node = inject(NodeInfoStore);
  private readonly clock = inject(Clock);

  protected readonly time = computed(() => clockTime(this.clock.now(), true));
  protected readonly loading = computed(() => this.jobs.state() === 'idle' || this.jobs.state() === 'loading');
  protected readonly items = computed(() => {
    const node = this.node.node();
    return activityOf(this.jobs.items(), { selfId: node?.nodeId ?? null, selfName: node?.name ?? null });
  });
}
