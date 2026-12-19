import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Toasts } from '../../core/toasts';

@Component({
  selector: 'app-toast-region',
  templateUrl: './toast-region.html',
  styleUrl: './toast-region.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToastRegion {
  protected readonly toasts = inject(Toasts);
}
