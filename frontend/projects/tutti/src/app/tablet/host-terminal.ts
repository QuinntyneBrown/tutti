import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { ToastService, type ToastRef } from '@tutti/components';

/** Asks the node to open a terminal on this computer, one at a time (L2-307). The window itself is the answer. */
@Injectable({ providedIn: 'root' })
export class HostTerminal {
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private warning?: ToastRef;
  readonly opening = signal(false);

  open(): void {
    if (this.opening()) return;
    this.opening.set(true);
    this.warning?.dismiss();
    this.http.post('/api/node/terminal', null).subscribe({
      next: () => this.opening.set(false),
      error: () => {
        this.opening.set(false);
        this.warning = this.toasts.show({
          tone: 'warning',
          title: "Couldn't open a terminal",
          text: 'Try again, or open one on this computer yourself.',
        });
      },
    });
  }
}
