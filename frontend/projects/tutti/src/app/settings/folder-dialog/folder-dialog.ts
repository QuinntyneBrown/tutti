import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  model,
  output,
  signal,
} from '@angular/core';
import type { Observable } from 'rxjs';
import {
  Button,
  Dialog,
  DialogFooter,
  FormField,
  InlineMessage,
  Select,
  TextField,
} from '@tutti/components';
import { JOB_ACCESS_URL, type JobFolder } from '../../core/job-access';

/** Adds, changes or removes a folder that jobs may use (L2-288). The node checks the folder. */
@Component({
  selector: 'app-folder-dialog',
  imports: [Button, Dialog, DialogFooter, FormField, InlineMessage, Select, TextField],
  templateUrl: './folder-dialog.html',
  styleUrl: './folder-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FolderDialog {
  private readonly http = inject(HttpClient);
  readonly open = model(false);
  readonly changed = output<void>();

  protected readonly was = signal<JobFolder | null>(null);
  protected readonly name = signal('');
  protected readonly path = signal('');
  protected readonly access = signal('write');
  protected readonly errors = signal<Record<string, string>>({});
  protected readonly failure = signal('');
  protected readonly busy = signal(false);
  protected readonly accesses = [
    { value: 'write', label: 'Read and write' },
    { value: 'read', label: 'Read only' },
  ];
  protected readonly accessHelp = computed(() =>
    this.access() === 'write'
      ? 'One job at a time can write.'
      : 'Each job works on its own copy, which takes time and space. An agent runs as you, so this prevents mistakes, not misuse.',
  );

  show(folder: JobFolder | null): void {
    this.was.set(folder);
    this.name.set(folder?.name ?? '');
    this.path.set(folder?.path ?? '');
    this.access.set(folder?.access ?? 'write');
    this.errors.set({});
    this.failure.set('');
    this.open.set(true);
  }

  protected submit(event: Event): void {
    event.preventDefault();
    const name = this.name().trim();
    const errors = {
      ...(!name && { name: 'Give the folder a name.' }),
      ...(!this.path().trim() && { path: 'Enter the whole path of the folder.' }),
    };
    this.errors.set(errors);
    if (Object.keys(errors).length) return;
    const was = this.was()?.name;
    this.send(
      this.http.put(this.url(was ?? name), {
        path: this.path().trim(),
        access: this.access(),
        ...(was && { name }),
      }),
    );
  }

  protected remove(): void {
    this.send(this.http.delete(this.url(this.was()!.name)));
  }

  private url(name: string): string {
    return `${JOB_ACCESS_URL}/folders/${encodeURIComponent(name)}`;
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
        const errors =
          e.status === 400 ? (e.error?.errors as Record<string, string[]> | undefined) : undefined;
        if (errors)
          this.errors.set(
            Object.fromEntries(
              Object.entries(errors).map(([field, messages]) => [field, messages[0]]),
            ),
          );
        else this.failure.set('Couldn’t save the folder. Try again.');
      },
    });
  }
}
