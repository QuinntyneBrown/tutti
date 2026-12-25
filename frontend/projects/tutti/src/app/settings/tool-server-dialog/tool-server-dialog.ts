import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  model,
  output,
  signal,
} from '@angular/core';
import type { Observable, Subscription } from 'rxjs';
import {
  Button,
  Dialog,
  DialogFooter,
  FormField,
  InlineMessage,
  Select,
  TextField,
} from '@tutti/components';
import { JOB_ACCESS_URL, type ToolServer } from '../../core/job-access';

type TestResult =
  | { readonly ok: true; readonly tools: readonly string[] }
  | { readonly ok: false; readonly error: string };

/** Adds, tests, changes or removes a tool server (L2-290). */
@Component({
  selector: 'app-tool-server-dialog',
  imports: [Button, Dialog, DialogFooter, FormField, InlineMessage, Select, TextField],
  templateUrl: './tool-server-dialog.html',
  styleUrl: './tool-server-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ToolServerDialog {
  private readonly http = inject(HttpClient);
  readonly signIns = input<readonly string[]>([]);
  readonly open = model(false);
  readonly changed = output<void>();

  protected readonly was = signal<ToolServer | null>(null);
  protected readonly name = signal('');
  protected readonly target = signal('');
  protected readonly signIn = signal('');
  protected readonly errors = signal<Record<string, string>>({});
  protected readonly failure = signal('');
  protected readonly busy = signal(false);
  protected readonly testing = signal(false);
  protected readonly result = signal<{ tone: 'info' | 'danger'; text: string } | null>(null);
  protected readonly choices = computed(() => [
    { value: '', label: 'None' },
    ...this.signIns().map((name) => ({ value: name, label: name })),
  ]);
  protected readonly signInHelp = computed(() =>
    this.signIn() ? 'Every step that may use this tool server acts with this account.' : '',
  );
  private test$?: Subscription;

  constructor() {
    // A result is only about what was tested.
    effect(() => {
      this.target();
      this.signIn();
      this.open();
      this.forget();
    });
  }

  show(server: ToolServer | null): void {
    this.was.set(server);
    this.name.set(server?.name ?? '');
    this.target.set(server?.target ?? '');
    this.signIn.set(server?.signIn ?? '');
    this.errors.set({});
    this.failure.set('');
    this.open.set(true);
  }

  private forget(): void {
    this.test$?.unsubscribe();
    this.testing.set(false);
    this.result.set(null);
  }

  private body(): { target: string; signIn: string | null } {
    return { target: this.target().trim(), signIn: this.signIn() || null };
  }

  private check(withName: boolean): boolean {
    const errors: Record<string, string> = {};
    if (withName && !this.name().trim()) errors['name'] = 'Give the tool server a name.';
    if (!this.target().trim()) errors['target'] = 'Enter a command or an address.';
    this.errors.set(errors);
    return !Object.keys(errors).length;
  }

  protected test(): void {
    if (!this.check(false)) return;
    this.forget();
    this.failure.set('');
    this.testing.set(true);
    this.test$ = this.http
      .post<TestResult>(`${JOB_ACCESS_URL}/tool-servers/test`, this.body())
      .subscribe({
        next: (r) => {
          this.testing.set(false);
          this.result.set(
            r.ok
              ? { tone: 'info', text: found(r.tools) }
              : { tone: 'danger', text: `Couldn’t connect. ${r.error}` },
          );
        },
        error: (e: HttpErrorResponse) => {
          this.testing.set(false);
          this.refuse(e, 'Couldn’t test the connection. Try again.');
        },
      });
  }

  protected submit(event: Event): void {
    event.preventDefault();
    if (!this.check(true)) return;
    const name = this.name().trim();
    const was = this.was()?.name;
    this.send(this.http.put(this.url(was ?? name), { ...this.body(), ...(was && { name }) }));
  }

  protected remove(): void {
    this.send(this.http.delete(this.url(this.was()!.name)));
  }

  private url(name: string): string {
    return `${JOB_ACCESS_URL}/tool-servers/${encodeURIComponent(name)}`;
  }

  private send(request: Observable<unknown>): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.failure.set('');
    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.open.set(false);
        this.changed.emit();
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        this.refuse(e, 'Couldn’t save the tool server. Try again.');
      },
    });
  }

  private refuse(e: HttpErrorResponse, otherwise: string): void {
    const errors =
      e.status === 400 ? (e.error?.errors as Record<string, string[]> | undefined) : undefined;
    if (errors)
      this.errors.set(
        Object.fromEntries(Object.entries(errors).map(([field, messages]) => [field, messages[0]])),
      );
    else this.failure.set(otherwise);
  }
}

/** "Connected. 12 tools: a, b, c and 9 more." */
function found(tools: readonly string[]): string {
  const more = tools.length - 3;
  return (
    `Connected. ${tools.length} ${tools.length === 1 ? 'tool' : 'tools'}: ` +
    tools.slice(0, 3).join(', ') +
    (more > 0 ? ` and ${more} more.` : '.')
  );
}
