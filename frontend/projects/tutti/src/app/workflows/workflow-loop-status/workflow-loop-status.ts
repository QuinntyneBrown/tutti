import { HttpClient } from '@angular/common/http';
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
import { cadence } from '../interval';
import { loopsUrl, type WorkflowSchedule } from '../workflow';

const date = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

@Component({
  selector: 'app-workflow-loop-status',
  templateUrl: './workflow-loop-status.html',
  styleUrl: './workflow-loop-status.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Button, Icon, RouterLink],
})
export class WorkflowLoopStatus {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  readonly schedule = input.required<WorkflowSchedule>();
  readonly listing = input(false);
  readonly stopped = output<void>();
  protected readonly stopping = signal(false);
  protected readonly error = signal(false);
  protected readonly summary = computed(() => {
    const item = this.schedule();
    return item.stopped
      ? 'Loop stopped'
      : cadence(item.seconds) + ' · Next ' + date.format(new Date(item.nextAt));
  });
  protected stop(): void {
    if (this.stopping() || this.schedule().stopped) return;
    this.error.set(false);
    this.stopping.set(true);
    this.http
      .post(loopsUrl + '/' + this.schedule().id + '/stop', null)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.stopped.emit();
          this.stopping.set(false);
        },
        error: () => {
          this.stopping.set(false);
          this.error.set(true);
        },
      });
  }
}
