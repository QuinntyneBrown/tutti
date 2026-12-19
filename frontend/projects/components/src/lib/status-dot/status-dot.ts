import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** A computer's state, as the status dot and the network ring draw it. */
export type ComputerState = 'running' | 'idle' | 'paused' | 'offline' | 'incompatible';
export type StatusDotState = ComputerState | 'ok';

/**
 * A computer's state as a 10px dot (Magic Patterns StatusDot). Decorative: always pair it
 * with the state in words.
 */
@Component({
  selector: 'tutti-status-dot',
  templateUrl: './status-dot.html',
  styleUrl: './status-dot.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    'aria-hidden': 'true',
  },
})
export class StatusDot {
  readonly state = input.required<StatusDotState>();
  readonly size = input<'sm' | 'md'>('md');

  protected readonly classes = computed(
    () => `status-dot status-dot--${this.state()}${this.size() === 'sm' ? ' status-dot--sm' : ''}`,
  );
}
