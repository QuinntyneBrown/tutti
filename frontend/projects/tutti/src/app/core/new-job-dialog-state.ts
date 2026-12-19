import { Injectable, signal } from '@angular/core';

/** Whether the New job dialog is open; the header and the empty Jobs panel both open it (L2-037). */
@Injectable({ providedIn: 'root' })
export class NewJobDialogState {
  readonly opened = signal(false);

  open(): void {
    this.opened.set(true);
  }
}
