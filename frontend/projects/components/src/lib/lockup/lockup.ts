import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RING_CENTRE, RING_NODES, RING_RADIUS } from '../brand/ring';

/**
 * The Tutti lockup: mark and wordmark in one SVG, so they scale together and
 * share a baseline. Its height comes from CSS (the header uses 24px).
 */
@Component({
  selector: 'tutti-lockup',
  templateUrl: './lockup.html',
  styleUrl: './lockup.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Lockup {
  protected readonly centre = RING_CENTRE;
  protected readonly radius = RING_RADIUS;
  protected readonly nodes = RING_NODES;
}
