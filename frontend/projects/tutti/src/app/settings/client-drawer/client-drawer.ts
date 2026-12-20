import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, model, output, signal, untracked } from '@angular/core';
import {
  Button,
  DescriptionList,
  Drawer,
  DrawerEyebrow,
  DrawerFooter,
  Fact,
  FormField,
  InlineMessage,
  TextField,
  TokenStatus,
} from '@tutti/components';
import { Clock } from '../../core/clock';
import { ClientTokensStore, SAVE_FAILED, lastUsedText, shortDate, tokenState, type ClientTokenInfo } from '../../core/client-tokens';

/**
 * A client's drawer (L2-061, MP Clients `client`), opened from its row: the token's prefix, when it
 * was created and last used, a **Name** field with **Save changes**, and **Revoke token**, which asks
 * first in the Revoke dialog. A revoked client shows its revoked date, the note and **Close**.
 * The drawer returns focus to the control that opened it.
 */
@Component({
  selector: 'app-client-drawer',
  imports: [Drawer, DrawerEyebrow, DrawerFooter, Button, DescriptionList, Fact, FormField, TextField, InlineMessage, TokenStatus],
  templateUrl: './client-drawer.html',
  styleUrl: './client-drawer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientDrawer {
  private readonly store = inject(ClientTokensStore);
  private readonly clock = inject(Clock);

  readonly token = input<ClientTokenInfo | null>(null);
  readonly open = model(false);
  /** The owner asked to revoke: the page opens the Revoke dialog over the drawer. */
  readonly revoke = output<void>();
  readonly saved = output<ClientTokenInfo>();

  protected readonly name = signal('');
  protected readonly error = signal('');
  protected readonly failure = signal('');
  protected readonly busy = signal(false);

  protected readonly view = computed(() => {
    const t = this.token();
    if (!t) return null;
    return {
      state: tokenState(t),
      prefix: `tutti_${t.prefix}…`,
      created: shortDate(t.createdAt),
      lastUsed: t.lastUsedAt ? lastUsedText(t.lastUsedAt, this.clock.now()) : 'Never',
      revoked: t.revokedAt ? shortDate(t.revokedAt) : null,
    };
  });

  constructor() {
    // Each time it opens, the field starts from the client's current name.
    effect(() => {
      if (this.open()) untracked(() => this.reset());
    });
  }

  private reset(): void {
    this.name.set(this.token()?.name ?? '');
    this.error.set('');
    this.failure.set('');
    this.busy.set(false);
  }

  protected save(event?: Event): void {
    event?.preventDefault();
    const token = this.token();
    if (!token || this.busy()) return;
    const name = this.name().trim();
    this.failure.set('');
    if (!name) {
      this.error.set('Give the client a name.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    this.store.rename(token.id, name).subscribe({
      next: (renamed) => {
        this.busy.set(false);
        this.open.set(false);
        this.saved.emit(renamed);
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
