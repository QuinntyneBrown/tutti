import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { Icon, type IconName } from '../icon/icon';

/** One statement of the consent list, with its decorative icon. */
export interface ConsentItem {
  readonly icon: IconName;
  readonly text: string;
}

/**
 * The body of Magic Patterns' AcceptJobsDialog (L2-049): a plain list of
 * statements, each with a 28px icon tile on the raised ground.
 */
@Component({
  selector: 'tutti-consent-list',
  templateUrl: './consent-list.html',
  styleUrl: './consent-list.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConsentList {
  readonly items = input.required<readonly ConsentItem[]>();
}
