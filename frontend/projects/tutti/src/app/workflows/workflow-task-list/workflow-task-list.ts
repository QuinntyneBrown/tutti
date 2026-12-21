import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button, Icon } from '@tutti/components';
import type { WorkflowTaskBatch } from '../workflow';

@Component({
  selector: 'app-workflow-task-list',
  templateUrl: './workflow-task-list.html',
  styleUrl: './workflow-task-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink],
})
export class WorkflowTaskList {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  readonly batch = input.required<WorkflowTaskBatch>();
  readonly runId = input.required<string>();
  readonly loop = input(false);
  readonly changed = output<void>();
  protected readonly busy = signal<'approve' | 'dismiss' | undefined>(undefined);
  protected readonly error = signal('');

  protected decide(action: 'approve' | 'dismiss'): void {
    if (this.busy() || this.batch().state !== 'Review') return;
    this.error.set('');
    this.busy.set(action);
    const path =
      '/api/workflows/' + encodeURIComponent(this.runId()) + '/tasks/' + this.batch().cardId;
    this.http
      .post(path + '/' + action, null)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.busy.set(undefined);
          this.changed.emit();
        },
        error: (response: HttpErrorResponse) => {
          this.busy.set(undefined);
          if (response.status === 409) this.changed.emit();
          this.error.set(
            action === 'approve'
              ? 'Couldn’t queue the jobs. Try again.'
              : 'Couldn’t dismiss the tasks. Try again.',
          );
        },
      });
  }
}
