import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type SpinnerSize = 'md' | 'lg';

/**
 * A spinner for short waits next to what is loading. With a label it is a
 * status named for what loads; without one it is hidden, because the text
 * beside it says the same. `<tutti-spinner label="Loading jobs" />`
 */
@Component({
  selector: 'tutti-spinner',
  templateUrl: './spinner.html',
  styleUrl: './spinner.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.role]': 'label() ? "status" : null',
    '[attr.aria-label]': 'label() || null',
    '[attr.aria-hidden]': 'label() ? null : "true"',
  },
})
export class Spinner {
  readonly size = input<SpinnerSize>('md');
  readonly label = input('');

  protected readonly classes = computed(() => `spinner spinner--${this.size()}`);
}
