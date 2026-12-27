import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { OpenDialogs } from '../dialog/open-dialogs';
import { FullScreenToggle } from '../full-screen-toggle/full-screen-toggle';
import { Icon, type IconName } from '../icon/icon';

/** One of the few places of tablet mode. */
export interface TouchPlace {
  readonly label: string;
  readonly href: string;
  readonly icon: IconName;
  readonly current?: boolean;
  /** The one action that is a place too (New job), filled with the accent. */
  readonly primary?: boolean;
  /** How many things need the owner; nothing is shown for zero. */
  readonly count?: number;
}

/** A tap on a place; call event.preventDefault() to route in the app. */
export interface TouchPlaceEvent {
  readonly place: TouchPlace;
  readonly event: MouseEvent;
}

/**
 * The frame of tablet mode (MP Tablet mode, L2-297): large places at the side of a landscape screen,
 * where a thumb rests, or at the bottom in portrait, and one scrolling page beside them.
 */
@Component({
  selector: 'tutti-touch-layout',
  templateUrl: './touch-layout.html',
  styleUrl: './touch-layout.scss',
  imports: [FullScreenToggle, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'touch-layout', '[class.touch-layout--right]': "side() === 'right'" },
})
export class TouchLayout {
  readonly places = input.required<readonly TouchPlace[]>();
  readonly side = input<'left' | 'right'>('left');
  readonly label = input('Tablet mode');
  readonly navigate = output<TouchPlaceEvent>();
  protected readonly dialogOpen = inject(OpenDialogs).any;
}
