import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../icon/icon';
import { FeedbackTone, TONE_ICON } from '../inline-message/tone';

/**
 * Magic Patterns' Banner: a full-width band under the header for factory-wide news (looking for
 * peers, back in sync, clock skew, secret rotated, incompatible peer). A 4px toned edge, a tone icon,
 * muted text and an optional Signal-ink action. No dismiss: it stays until the condition clears.
 * role="alert" for warning and danger, role="status" otherwise.
 */
@Component({
  selector: 'tutti-banner',
  templateUrl: './banner.html',
  styleUrl: './banner.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': '"banner banner--" + tone()',
    '[attr.role]': 'tone() === "warning" || tone() === "danger" ? "alert" : "status"',
  },
})
export class Banner {
  readonly tone = input<FeedbackTone>('info');
  /** The label of the optional action, e.g. "How to fix". */
  readonly action = input<string>();
  readonly acted = output<void>();
  protected readonly icon = computed(() => TONE_ICON[this.tone()]);
}
