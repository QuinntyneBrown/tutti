import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../icon/icon';
import { FeedbackTone, TONE_ICON } from './tone';

export { TONE_ICON, type FeedbackTone } from './tone';

/**
 * Magic Patterns' InlineMessage, inside a dialog or panel: a failed request, a summary of invalid
 * fields, a warning before acting. A tone icon, then muted text opened by a default-colour lead.
 * role="alert" for danger, role="status" otherwise.
 */
@Component({
  selector: 'tutti-inline-message',
  templateUrl: './inline-message.html',
  styleUrl: './inline-message.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': '"inline-message inline-message--" + tone()',
    '[attr.role]': 'tone() === "danger" ? "alert" : "status"',
  },
})
export class InlineMessage {
  readonly tone = input<FeedbackTone>('info');
  /** The opening sentence, in the default text colour. */
  readonly lead = input<string>();
  protected readonly icon = computed(() => TONE_ICON[this.tone()]);
}
