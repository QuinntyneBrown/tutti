import { ChangeDetectionStrategy, Component, Directive, computed, input } from '@angular/core';
import { Icon } from '../icon/icon';
import { FeedbackTone, TONE_ICON } from '../inline-message/tone';

/** Marks content projected into the alert actions row: `<a tuttiAlertActions>`. */
@Directive({ selector: '[tuttiAlertActions]' })
export class AlertActions {}

/**
 * A bordered message with a 4px toned left edge: a tone icon, an optional title and the text, then
 * optional actions. Serves docs and the Issues Viewer; the product uses the banner and inline message.
 * role="alert" for danger, role="status" otherwise.
 */
@Component({
  selector: 'tutti-alert',
  templateUrl: './alert.html',
  styleUrl: './alert.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': '"alert alert--" + tone()',
    '[attr.role]': 'tone() === "danger" ? "alert" : "status"',
  },
})
export class Alert {
  readonly tone = input<FeedbackTone>('info');
  readonly heading = input<string>();
  protected readonly icon = computed(() => TONE_ICON[this.tone()]);
}
