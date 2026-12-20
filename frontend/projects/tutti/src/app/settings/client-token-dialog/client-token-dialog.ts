import { ChangeDetectionStrategy, Component, computed, input, model, signal } from '@angular/core';
import { Button, CopyButton, Dialog, DialogFooter, InlineMessage } from '@tutti/components';
import type { CreatedClientToken } from '../../core/client-tokens';

/**
 * The new token, shown once (L2-059, MP Clients `new-token`): "Token for “<name>”", the warning,
 * the token in a box it wraps inside, **Copy**, and **I've stored it**, which reads **Done** once
 * the token was copied. The token lives only in this dialog: closing it forgets the token.
 */
@Component({
  selector: 'app-client-token-dialog',
  imports: [Dialog, DialogFooter, Button, CopyButton, InlineMessage],
  templateUrl: './client-token-dialog.html',
  styleUrl: './client-token-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientTokenDialog {
  readonly open = model(false);
  readonly token = input<CreatedClientToken | null>(null);

  protected readonly copied = signal(false);
  protected readonly heading = computed(() => `Token for “${this.token()?.name ?? ''}”`);

  reset(): void {
    this.copied.set(false);
  }
}
