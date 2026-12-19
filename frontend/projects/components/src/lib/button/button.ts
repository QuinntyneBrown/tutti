import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
} from '@angular/core';
import { Icon } from '../icon/icon';

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'danger';
export type ButtonSize = 'sm' | 'md';

/**
 * The Tutti button, applied to a native <button> so it keeps its keyboard and
 * form behaviour: `<button tutti-button variant="primary">New job</button>`.
 * Busy shows a spinner, sets aria-busy and disables the button (Magic Patterns ui.tsx).
 */
@Component({
  selector: 'button[tutti-button]',
  templateUrl: './button.html',
  styleUrl: './button.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.type]': 'type()',
    '[disabled]': 'disabled() || busy()',
    '[attr.aria-busy]': 'busy() ? "true" : null',
  },
})
export class Button {
  readonly variant = input<ButtonVariant>('secondary');
  readonly size = input<ButtonSize>('md');
  readonly type = input<'button' | 'submit' | 'reset'>('button');
  readonly busy = input(false, { transform: booleanAttribute });
  readonly disabled = input(false, { transform: booleanAttribute });

  protected readonly classes = computed(
    () => `button button--${this.variant()} button--${this.size()}`,
  );
}
