import { ChangeDetectionStrategy, Component, booleanAttribute, computed, input } from '@angular/core';
import { RING_CENTRE, RING_NODES, RING_RADIUS } from '../brand/ring';

export type LockupSize = 'md' | 'lg';

/**
 * The Tutti lockup: mark and wordmark in one SVG, so they scale together and
 * share a baseline. 24px tall (the header) or 64px large. On a surface rather
 * than the canvas, set `surface` so the nodes' halo matches the ground.
 */
@Component({
  selector: 'tutti-lockup',
  templateUrl: './lockup.html',
  styleUrl: './lockup.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': 'classes()' },
})
export class Lockup {
  readonly size = input<LockupSize>('md');
  readonly surface = input(false, { transform: booleanAttribute });

  protected readonly centre = RING_CENTRE;
  protected readonly radius = RING_RADIUS;
  protected readonly nodes = RING_NODES;

  protected readonly classes = computed(
    () => `lockup--${this.size()}${this.surface() ? ' lockup--on-surface' : ''}`,
  );
}
