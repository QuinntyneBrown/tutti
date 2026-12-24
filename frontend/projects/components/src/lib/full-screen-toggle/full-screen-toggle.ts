import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { FullScreenService } from '../full-screen/full-screen.service';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';

/**
 * The header's Full screen button (L2-267). Renders nothing, and takes no space, where full
 * screen is unavailable. One name, `Full screen`; `aria-pressed` and the tooltip carry the state.
 */
@Component({
  selector: 'tutti-full-screen-toggle',
  templateUrl: './full-screen-toggle.html',
  styleUrl: './full-screen-toggle.scss',
  imports: [IconButton, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FullScreenToggle {
  protected readonly screen = inject(FullScreenService);
  protected readonly tooltip = computed(() =>
    this.screen.active() ? 'Exit full screen' : 'Enter full screen',
  );

  protected toggle(): void {
    void this.screen.toggle();
  }
}
