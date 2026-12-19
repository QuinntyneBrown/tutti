import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';
import { RING_CENTRE, RING_NODES, RING_RADIUS } from '../brand/ring';

/**
 * The Tutti mark: five Signal nodes on one ring, drawn in theme colours. 56px
 * by default (the welcome page). On a surface rather than the canvas, set
 * `surface` so the nodes' halo matches the ground.
 */
@Component({
  selector: 'tutti-mark',
  templateUrl: './mark.html',
  styleUrl: './mark.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.mark--on-surface]': 'surface()' },
})
export class Mark {
  /** Width and height in CSS pixels; leave unset for the 56px default or to size with CSS. */
  readonly size = input<number | undefined>(undefined);
  readonly surface = input(false, { transform: booleanAttribute });

  protected readonly centre = RING_CENTRE;
  protected readonly radius = RING_RADIUS;
  protected readonly nodes = RING_NODES;
}
