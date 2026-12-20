import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  model,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { Button, Dialog, DialogFooter, Form, FormField, InlineMessage, Textarea, ToastService } from '@tutti/components';
import { FactoryStore, type Factory } from '../../core/factory-store';

const INVALID = "That join code isn't valid. Check it and try again.";

/**
 * Join a factory (L2-035 AC2-AC3, L2-005; MP Welcome join dialog): the join code in a mono
 * field; POST /api/factory/join, then the factory page and "Joined <factory name>".
 */
@Component({
  selector: 'app-join-factory-dialog',
  imports: [Dialog, DialogFooter, Form, FormField, Textarea, InlineMessage, Button],
  templateUrl: './join-factory-dialog.html',
  styleUrl: './join-factory-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JoinFactoryDialog {
  private readonly http = inject(HttpClient);
  private readonly store = inject(FactoryStore);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly open = model(false);
  protected readonly code = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  /** The failed state: its lead and text, or null. */
  protected readonly failed = signal<{ lead: string; text: string } | null>(null);

  protected cancel(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected submit(): void {
    if (this.busy()) return;
    const joinCode = this.code().trim();
    this.failed.set(null);
    if (!joinCode) {
      this.invalid('Paste the join code.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    this.http.post<Factory | null>('/api/factory/join', { joinCode }).subscribe({
      next: async (factory) => {
        if (factory?.name) this.store.joined(factory);
        else await this.store.load();
        const name = this.store.factory()?.name;
        this.toasts.show({ tone: 'success', title: name ? `Joined ${name}` : 'Joined the factory' });
        this.busy.set(false);
        this.open.set(false);
        void this.router.navigateByUrl('/jobs');
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        if (error.status === 400) this.invalid(INVALID);
        else this.failed.set(failure(error.status));
      },
    });
  }

  private invalid(message: string): void {
    this.error.set(message);
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>('[role="dialog"] [aria-invalid="true"]')?.focus(),
      { injector: this.injector },
    );
  }
}

function failure(status: number): { lead: string; text: string } {
  if (status === 429) return { lead: 'Too many tries.', text: 'Wait a minute before you try another join code.' };
  if (status === 404) {
    return { lead: "This computer didn't join.", text: "This version of Tutti can't join factories yet. Nothing was changed." };
  }
  return { lead: "This computer didn't join.", text: "Tutti on this computer didn't answer. Try again." };
}
