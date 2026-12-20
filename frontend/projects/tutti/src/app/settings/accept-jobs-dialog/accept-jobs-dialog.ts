import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, model, output, signal } from '@angular/core';
import { Button, ConsentList, Dialog, DialogFooter, InlineMessage, type ConsentItem } from '@tutti/components';
import type { NodeSettings } from '../../core/node-settings';

/**
 * The owner's consent before this computer runs other people's jobs (L2-049 AC2, MP
 * AcceptJobsDialog). "I understand, accept jobs" sends PUT /api/node/settings
 * `{ accepting: true }`; accepting turns on only when the node says so.
 */
@Component({
  selector: 'app-accept-jobs-dialog',
  imports: [Dialog, DialogFooter, ConsentList, InlineMessage, Button],
  templateUrl: './accept-jobs-dialog.html',
  styleUrl: './accept-jobs-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AcceptJobsDialog {
  private readonly http = inject(HttpClient);

  readonly open = model(false);
  /** The factory's name, or null while this computer is its own factory. */
  readonly factoryName = input<string | null>(null);
  /** Emits once the node has turned accepting on. */
  readonly accepted = output<void>();

  protected readonly busy = signal(false);
  protected readonly failed = signal<string | null>(null);
  protected readonly heading = computed(() => {
    const name = this.factoryName();
    return name ? `Let ${name} run jobs on this computer?` : 'Let other computers run jobs on this computer?';
  });
  protected readonly description = computed(() => {
    const name = this.factoryName();
    return `Anyone in ${name ?? 'your factory'} can queue a job that runs here, with your local sign-ins.`;
  });
  protected readonly items: readonly ConsentItem[] = [
    { icon: 'user-round', text: 'Agents start in your user account and can use your Git, GitHub and agent sign-ins.' },
    { icon: 'folder-lock', text: 'They can read and change files in their own job folder, and run commands there.' },
    { icon: 'key-round', text: 'Your keys and tokens never leave this computer, and you can pause at any time.' },
  ];

  protected cancel(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected confirm(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.failed.set(null);
    this.http.put<NodeSettings>('/api/node/settings', { accepting: true }).subscribe({
      next: () => {
        this.busy.set(false);
        this.accepted.emit();
        this.open.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        this.failed.set(
          error.status === 404
            ? "This version of Tutti can't change it yet."
            : "Tutti on this computer didn't answer. Try again.",
        );
      },
    });
  }
}
