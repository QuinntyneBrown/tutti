import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  model,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button, Dialog, DialogFooter, InlineMessage, SortHeader, Table, type Sort } from '@tutti/components';
import { schedulesUrl } from '../../scheduling/schedule';
import { loopsUrl } from '../workflow';
import { fullDate, relativeDay, type ScheduleRow } from '../workflow-list';

/** The Schedules tab: active loops and scheduled workflows, stopped only after a question (L2-293 AC8). */
@Component({
  selector: 'app-workflow-schedule-table',
  imports: [Button, Dialog, DialogFooter, InlineMessage, RouterLink, SortHeader, Table],
  templateUrl: './workflow-schedule-table.html',
  styleUrl: './workflow-schedule-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowScheduleTable {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  readonly rows = input.required<readonly ScheduleRow[]>();
  readonly sort = model.required<Sort>();
  /** The schedule with this id will not start again. */
  readonly stopped = output<string>();

  protected readonly asking = signal<ScheduleRow | null>(null);
  protected readonly open = signal(false);
  protected readonly stopping = signal(false);
  protected readonly failed = signal(false);
  protected readonly day = relativeDay;
  protected readonly full = fullDate;

  protected ask(row: ScheduleRow): void {
    this.failed.set(false);
    this.asking.set(row);
    this.open.set(true);
  }

  protected stop(): void {
    const row = this.asking();
    if (!row || this.stopping()) return;
    this.stopping.set(true);
    this.failed.set(false);
    const done = () => {
      this.stopping.set(false);
      this.open.set(false);
      this.stopped.emit(row.id);
    };
    const request = row.loop
      ? this.http.post(loopsUrl + '/' + row.id + '/stop', null)
      : this.http.delete(schedulesUrl + '/' + row.id);
    request.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: done,
      error: (e: HttpErrorResponse) => {
        if (e.status === 404) return done(); // It already ended.
        this.stopping.set(false);
        this.failed.set(true);
      },
    });
  }
}
