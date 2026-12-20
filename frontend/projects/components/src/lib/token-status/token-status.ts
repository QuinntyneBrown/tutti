import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon } from '../icon/icon';

export type TokenState = 'active' | 'never-used' | 'revoked';

/**
 * A client token's status (Magic Patterns `TokenStatus`, L2-059, L2-061): **Active** with a green dot
 * on the raised ground, **Never used** with a hollow dot in a 1px ring, or **Revoked** with an × and,
 * from 992 px, the date it was revoked. The word carries the meaning, not the colour.
 */
@Component({
  selector: 'tutti-token-status',
  templateUrl: './token-status.html',
  styleUrl: './token-status.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class]': '"token-status token-status--" + state()' },
})
export class TokenStatus {
  readonly state = input.required<TokenState>();
  /** When it was revoked, as the page shows dates: "21 Apr 2025". */
  readonly revokedOn = input<string | null>(null);
}
