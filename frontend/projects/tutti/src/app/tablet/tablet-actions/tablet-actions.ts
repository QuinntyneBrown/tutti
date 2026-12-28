import { ChangeDetectionStrategy, Component, booleanAttribute, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { FullScreenToggle, Icon, OpenDialogs } from '@tutti/components';
import { TabletMode } from '../../core/tablet-mode';
import { HostTerminal } from '../host-terminal';

/** Screen controls shared by the five places and Across the room (L2-305 to L2-307). */
@Component({
  selector: 'app-tablet-actions',
  imports: [FullScreenToggle, Icon],
  templateUrl: './tablet-actions.html',
  styleUrl: './tablet-actions.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'tablet-actions',
    '[class.tablet-actions--bar]': 'bar()',
    '[class.tablet-actions--host]': 'mode.canLeave',
    '[class.tablet-actions--right]': "bar() && mode.side() === 'right'",
  },
})
export class TabletActions {
  readonly bar = input(false, { transform: booleanAttribute });
  protected readonly mode = inject(TabletMode);
  protected readonly terminal = inject(HostTerminal);
  protected readonly dialogOpen = inject(OpenDialogs).any;
  private readonly router = inject(Router);

  protected desktop(): void {
    this.mode.leave();
    void this.router.navigateByUrl('/jobs');
  }
}
