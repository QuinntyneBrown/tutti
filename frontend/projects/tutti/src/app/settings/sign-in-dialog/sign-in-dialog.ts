import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  model,
  output,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Observable } from 'rxjs';
import {
  Button,
  Checkbox,
  Dialog,
  DialogFooter,
  FormField,
  InlineMessage,
  TextField,
} from '@tutti/components';
import { JOB_ACCESS_URL, type AllowedWorkflow, type SignIn } from '../../core/job-access';

interface ValueRow {
  readonly id: number;
  readonly variable: string;
  readonly value: string;
  /** The node already has a value for this variable. */
  readonly saved: boolean;
}

const when = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

/** Adds, changes or deletes a sign-in (L2-289). Values go in and are never shown again. */
@Component({
  selector: 'app-sign-in-dialog',
  imports: [
    Button,
    Checkbox,
    Dialog,
    DialogFooter,
    FormField,
    InlineMessage,
    RouterLink,
    TextField,
  ],
  templateUrl: './sign-in-dialog.html',
  styleUrl: './sign-in-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignInDialog {
  private readonly http = inject(HttpClient);
  readonly workflows = input<readonly AllowedWorkflow[]>([]);
  readonly open = model(false);
  readonly changed = output<void>();

  protected readonly was = signal<SignIn | null>(null);
  protected readonly uses = signal<readonly { id: string; text: string; link: string[] }[]>([]);
  protected readonly name = signal('');
  protected readonly rows = signal<readonly ValueRow[]>([]);
  protected readonly allowed = signal<ReadonlySet<string>>(new Set());
  protected readonly errors = signal<Record<string, string>>({});
  protected readonly failure = signal('');
  protected readonly busy = signal(false);
  private next = 0;

  show(signIn: SignIn | null): void {
    this.was.set(signIn);
    this.name.set(signIn?.name ?? '');
    this.rows.set((signIn?.variables ?? ['']).map((variable) => this.row(variable, !!signIn)));
    this.allowed.set(new Set(signIn?.workflows.map((w) => w.key)));
    this.uses.set(
      (signIn?.uses ?? []).map((use, i) => ({
        id: `${use.jobId}-${i}`,
        text: `${use.workflow} · ${use.title} · ${when.format(new Date(use.at))}`,
        link: use.runId ? ['/workflows', use.runId] : ['/jobs', use.jobId],
      })),
    );
    this.errors.set({});
    this.failure.set('');
    this.open.set(true);
  }

  private row(variable = '', saved = false): ValueRow {
    return { id: this.next++, variable, value: '', saved };
  }

  protected add(): void {
    this.rows.update((rows) => [...rows, this.row()]);
  }

  protected drop(id: number): void {
    this.rows.update((rows) => rows.filter((r) => r.id !== id));
  }

  protected edit(id: number, change: Partial<ValueRow>): void {
    this.rows.update((rows) => rows.map((r) => (r.id === id ? { ...r, ...change } : r)));
  }

  protected allow(key: string, on: boolean): void {
    this.allowed.update(
      (keys) => new Set(on ? [...keys, key] : [...keys].filter((k) => k !== key)),
    );
  }

  protected submit(event: Event): void {
    event.preventDefault();
    const name = this.name().trim();
    const rows = this.rows()
      .map((r) => ({ ...r, variable: r.variable.trim().toUpperCase() }))
      .filter((r) => r.variable || r.value);
    const errors: Record<string, string> = {};
    if (!name) errors['name'] = 'Give the sign-in a name.';
    if (new Set(rows.map((r) => r.variable)).size !== rows.length)
      errors['values'] = 'Use each variable once.';
    this.errors.set(errors);
    if (Object.keys(errors).length) return;
    const was = this.was()?.name;
    this.send(
      this.http.put(this.url(was ?? name), {
        values: Object.fromEntries(rows.map((r) => [r.variable, r.value || null])),
        workflows: [...this.allowed()],
        ...(was && { name }),
      }),
    );
  }

  protected remove(): void {
    this.send(this.http.delete(this.url(this.was()!.name)));
  }

  private url(name: string): string {
    return `${JOB_ACCESS_URL}/sign-ins/${encodeURIComponent(name)}`;
  }

  private send(request: Observable<unknown>): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.failure.set('');
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.rows.set([]); // the page doesn't keep what was typed
        this.open.set(false);
        this.changed.emit();
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        const errors =
          e.status === 400 ? (e.error?.errors as Record<string, string[]> | undefined) : undefined;
        if (errors)
          this.errors.set(
            Object.fromEntries(
              Object.entries(errors).map(([field, messages]) => [field, messages[0]]),
            ),
          );
        else
          this.failure.set(
            (e.status === 503 && e.error?.title) || 'Couldn’t save the sign-in. Try again.',
          );
      },
    });
  }
}
