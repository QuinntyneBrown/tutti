import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** The tone dot: Signal for claims and failures, ok for results, warn for leaves and pauses. */
export type ActivityTone = 'claim' | 'pass' | 'fail' | 'leave' | 'info' | 'neutral';

/** One factory event, newest first. */
export interface ActivityItem {
  readonly id: string;
  /** Clock time, as "14:07:13". */
  readonly time: string;
  readonly tone: ActivityTone;
  /** The computer or job, in mono. */
  readonly who: string;
  /** What happened, starting with a lower-case verb: "claimed Implement CSV invoice export endpoint". */
  readonly text: string;
}

/**
 * The factory's recent events (Magic Patterns ActivityRow feed, L2-036 AC6): a mono clock time,
 * a 6px tone dot, who in mono and what happened in muted text. New items are not announced.
 */
@Component({
  selector: 'tutti-activity-feed',
  templateUrl: './activity-feed.html',
  styleUrl: './activity-feed.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ActivityFeed {
  readonly items = input.required<readonly ActivityItem[]>();
  readonly label = input('Recent activity');
}
