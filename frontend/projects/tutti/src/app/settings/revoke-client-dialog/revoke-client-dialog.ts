import { ChangeDetectionStrategy, Component, inject, input, model, output, signal } from '@angular/core';
import { Button, Dialog, DialogFooter, DialogText, InlineMessage } from '@tutti/components';
import { ClientTokensStore, SAVE_FAILED, type ClientTokenInfo } from '../../core/client-tokens';

/**
 * Revoke “<name>”? (L2-061 AC2, MP Clients `revoke`): what stops and what keeps running. **Keep token**
 * is focused first and closes it; the token is revoked only after **Revoke token**. If the node does
 * not answer, the token stays active and the dialog says so.
 */
@Component({
  selector: 'app-revoke-client-dialog',
  imports: [Dialog, DialogFooter, DialogText, Button, InlineMessage],
  templateUrl: './revoke-client-dialog.html',
  styleUrl: './revoke-client-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RevokeClientDialog {
  private readonly store = inject(ClientTokensStore);
  readonly token = input<ClientTokenInfo | null>(null);
  readonly open = model(false);
  readonly revoked = output<ClientTokenInfo>();

  protected readonly busy = signal(false);
  protected readonly failure = signal('');

  /** Starts without a failure each time it opens. */
  reset(): void {
    this.busy.set(false);
    this.failure.set('');
  }

  protected confirm(): void {
    const token = this.token();
    if (!token || this.busy()) return;
    this.busy.set(true);
    this.failure.set('');
    this.store.revoke(token.id).subscribe({
      next: (revoked) => {
        this.busy.set(false);
        this.open.set(false);
        this.revoked.emit(revoked);
      },
      error: () => {
        this.busy.set(false);
        this.failure.set(SAVE_FAILED);
      },
    });
  }
}
