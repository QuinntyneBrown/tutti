import { ChangeDetectionStrategy, Component, InjectionToken, booleanAttribute, computed, inject, input } from '@angular/core';
import { FullScreenService } from '../full-screen/full-screen.service';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';

/** Provided by the tablet shell so its pages and dialogs can use full screen by touch (L2-305). */
export const TABLET_FULL_SCREEN = new InjectionToken<boolean>('Tablet full screen', { factory: () => false });

/** The application owns its entry point and the lifetime of its root injector (L2-323). */
export const REFRESH_UI = new InjectionToken<() => void>('Refresh UI');

/** One name, Full screen. The pressed state and tooltip follow the browser (L2-267, L2-305). */
@Component({
  selector: 'tutti-full-screen-toggle',
  templateUrl: './full-screen-toggle.html',
  styleUrl: './full-screen-toggle.scss',
  imports: [IconButton, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FullScreenToggle {
  readonly refresh = input(false, { transform: booleanAttribute });

  protected readonly reload = inject(REFRESH_UI, { optional: true });

  protected readonly tablet = inject(TABLET_FULL_SCREEN);
  protected readonly screen = inject(FullScreenService);
  protected readonly tooltip = computed(() =>
    this.screen.active() ? 'Exit full screen' : 'Enter full screen',
  );

  protected toggle(): void {
    void this.screen.toggle(this.tablet);
  }
}
