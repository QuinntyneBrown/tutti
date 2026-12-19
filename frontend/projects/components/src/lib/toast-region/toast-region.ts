import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Toast } from '../toast/toast';
import { ToastService } from '../toast/toast.service';

/**
 * The fixed, polite live region that shows the `ToastService` toasts: bottom right from 640px, full
 * width above the bottom edge on phones, stacking upward 8px apart. Place it once in the app shell.
 */
@Component({
  selector: 'tutti-toast-region',
  templateUrl: './toast-region.html',
  styleUrl: './toast-region.scss',
  imports: [Toast],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'toast-region',
    'aria-live': 'polite',
  },
})
export class ToastRegion {
  protected readonly service = inject(ToastService);
}
