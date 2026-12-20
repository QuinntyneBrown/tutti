import { Injectable, computed, signal } from '@angular/core';

/**
 * How many dialogs are open. A drawer under an open dialog drops its scrim, so the page is
 * dimmed once, by the dialog (Magic Patterns shows one scrim under Leave, consent and Cancel job).
 */
@Injectable({ providedIn: 'root' })
export class OpenDialogs {
  private readonly count = signal(0);
  readonly any = computed(() => this.count() > 0);

  opened(): void {
    this.count.update((n) => n + 1);
  }

  closed(): void {
    this.count.update((n) => Math.max(0, n - 1));
  }
}
