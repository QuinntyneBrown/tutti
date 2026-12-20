import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../icon/icon';
import { TONE_ICON } from '../inline-message/tone';
import type { FeedbackTone } from '../inline-message/tone';

export type ToastTone = FeedbackTone;

/**
 * Magic Patterns' Toast: a surface card with a tone icon, a 14px semibold title, an optional muted
 * body and Signal-ink action, and a subtle × labelled Dismiss. Escape dismisses it while focused.
 * Usually rendered by `tutti-toast-region` from the `ToastService`. With `announce` false it is
 * `aria-live="off"`, for events the page announces in its own batched live region.
 */
@Component({
  selector: 'tutti-toast',
  templateUrl: './toast.html',
  styleUrl: './toast.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': '"toast toast--" + tone()',
    '[attr.aria-live]': 'announce() ? null : "off"',
    '(keydown.escape)': 'dismissed.emit()',
  },
})
export class Toast {
  readonly tone = input<ToastTone>('info');
  readonly heading = input.required<string>();
  readonly text = input<string>();
  /** The label of the optional action, e.g. "View job". */
  readonly action = input<string>();
  readonly dismissLabel = input('Dismiss');
  /** False keeps the polite region from reading it out: the page announces it another way. */
  readonly announce = input(true);
  readonly acted = output<void>();
  readonly dismissed = output<void>();
  protected readonly icon = computed(() => TONE_ICON[this.tone()]);
}
