import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, model, output, signal } from '@angular/core';
import { Button, Dialog, DialogFooter, FormField, InlineMessage, TextField } from '@tutti/components';
import { ClientTokensStore, SAVE_FAILED, type CreatedClientToken } from '../../core/client-tokens';

/**
 * New client (L2-059, MP Clients `new-client`): the client's name, then **Create token** posts it.
 * An empty name is refused here without a request; the node's answer for a taken or too long name
 * goes under the field; any other refusal, or no answer, shows above the footer and keeps the name.
 */
@Component({
  selector: 'app-new-client-dialog',
  imports: [Dialog, DialogFooter, Button, FormField, TextField, InlineMessage],
  templateUrl: './new-client-dialog.html',
  styleUrl: './new-client-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewClientDialog {
  private readonly store = inject(ClientTokensStore);
  readonly open = model(false);
  readonly created = output<CreatedClientToken>();

  protected readonly name = signal('');
  protected readonly error = signal('');
  protected readonly failure = signal('');
  protected readonly busy = signal(false);

  /** Starts empty each time it opens. */
  reset(): void {
    this.name.set('');
    this.error.set('');
    this.failure.set('');
    this.busy.set(false);
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const name = this.name().trim();
    this.failure.set('');
    if (!name) {
      this.error.set('Give the client a name.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    this.store.create(name).subscribe({
      next: (token) => {
        this.busy.set(false);
        this.open.set(false);
        this.created.emit(token);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        const nameError = e.error?.errors?.name?.[0] as string | undefined;
        if (nameError && (e.status === 400 || e.status === 409)) this.error.set(nameError);
        else if (e.status === 409 && e.error?.detail) this.failure.set(e.error.detail);
        else this.failure.set(SAVE_FAILED);
      },
    });
  }
}
