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
import {
  Button,
  Dialog,
  DialogFooter,
  DialogText,
  Form,
  FormField,
  InlineMessage,
  TextField,
  ToastService,
} from '@tutti/components';
import { FactoryStore, type Factory } from '../../core/factory-store';

/**
 * Create a factory (L2-035, L2-004; MP Welcome create dialog): the factory name, checked here
 * (1-64 characters) and by the API; POST /api/factory, then the factory page and a toast.
 */
@Component({
  selector: 'app-create-factory-dialog',
  imports: [Dialog, DialogFooter, DialogText, Form, FormField, TextField, InlineMessage, Button],
  templateUrl: './create-factory-dialog.html',
  styleUrl: './create-factory-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CreateFactoryDialog {
  private readonly http = inject(HttpClient);
  private readonly store = inject(FactoryStore);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly open = model(false);
  protected readonly name = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  /** The failed state's text after its lead, or null. */
  protected readonly failed = signal<string | null>(null);

  protected cancel(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected submit(): void {
    if (this.busy()) return;
    const name = this.name().trim();
    this.failed.set(null);
    if (!name || name.length > 64) {
      this.invalid('Enter a name of 1 to 64 characters.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    this.http.post<Factory>('/api/factory', { name }).subscribe({
      next: (factory) => {
        this.store.joined(factory);
        this.toasts.show({ tone: 'success', title: `Created ${factory.name}` });
        this.busy.set(false);
        this.open.set(false);
        void this.router.navigateByUrl('/jobs');
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        if (error.status === 400) this.invalid(nameError(error.error) ?? 'Enter a name of 1 to 64 characters.');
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

function nameError(body: unknown): string | null {
  const errors = (body as { errors?: Record<string, string[]> } | null)?.errors;
  const name = errors?.['name'];
  return Array.isArray(name) && name.length ? name.join(' ') : null;
}

function failure(status: number): string {
  if (status === 404) return "This version of Tutti can't create factories yet. Nothing was changed.";
  if (status === 409) return 'This computer is already in a factory.';
  return "This computer couldn't save the factory's secret. Try again.";
}
