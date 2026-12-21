import { inject, Injectable } from '@angular/core';
import { type ToastRef, ToastService } from '@tutti/components';

/** Keep only the latest workflow confirmation across editor, template and run navigation. */
@Injectable({ providedIn: 'root' })
export class WorkflowConfirmation {
  private readonly toasts = inject(ToastService);
  private current?: ToastRef;

  show(title: string, text: string): void {
    this.dismiss();
    this.current = this.toasts.show({ tone: 'success', title, text });
  }

  dismiss(): void {
    this.current?.dismiss();
    this.current = undefined;
  }
}
