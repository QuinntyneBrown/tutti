import { lifecycle } from '@tutti/components';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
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
  protected readonly lifecycle = lifecycle;
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  readonly batch = input.required<WorkflowTaskBatch>();
  readonly runId = input.required<string>();
  readonly loop = input(false);
  readonly changed = output<void>();
  protected readonly busy = signal<'approve' | 'dismiss' | undefined>(undefined);
  /** What started without the owner's approval, by the workflow's settings (L2-277). */
  protected readonly automatic = computed(() => {
    const released = (this.batch().releases ?? []).filter((r) => r.by === 'policy');
    const rounds = released.filter((r) => r.what === 'round').length;
    return [
      released.some((r) => r.what === 'first') && 'first task list',
      rounds && `${rounds} correction ${rounds === 1 ? 'round' : 'rounds'}`,
      released.some((r) => r.what === 'final') && 'final verification',
    ]
      .filter(Boolean)
      .join(', ');
  });
  protected readonly error = signal('');

  protected decide(action: 'approve' | 'dismiss'): void {
    if (this.busy() || (this.batch().state !== 'Review' && !this.batch().held)) return;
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
