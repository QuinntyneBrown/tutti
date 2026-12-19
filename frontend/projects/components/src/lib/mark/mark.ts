import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RING_CENTRE, RING_NODES, RING_RADIUS } from '../brand/ring';

/** The Tutti mark: five Signal nodes on one ring, drawn in theme colours. */
@Component({
  selector: 'tutti-mark',
  templateUrl: './mark.html',
  styleUrl: './mark.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Mark {
  /** Width and height in CSS pixels; leave unset to size with CSS. */
  readonly size = input<number | undefined>(undefined);

  protected readonly centre = RING_CENTRE;
  protected readonly radius = RING_RADIUS;
  protected readonly nodes = RING_NODES;
}
