import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button, Dialog, DialogFooter, Icon } from '@tutti/components';
import { cadence } from '../../workflows/interval';
import { schedulesUrl } from '../schedule';

interface ScheduleSummary {
  id: string;
  kind: 'job' | 'workflow';
  title: string;
  nextAt: string;
  everySeconds?: number;
  weeklyZone?: string;
  lastId?: string;
}

const local = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

@Component({
  selector: 'app-schedules-dialog',
  imports: [Button, Dialog, DialogFooter, Icon, RouterLink],
  styleUrl: './schedules-dialog.scss',
  templateUrl: './schedules-dialog.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SchedulesDialog {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  protected readonly open = signal(false);
  protected readonly entries = signal<ScheduleSummary[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly confirming = signal('');
  protected readonly stopping = signal(false);
  protected readonly stopError = signal(false);
  protected readonly stopped = signal(false);
  protected readonly zone = local.resolvedOptions().timeZone;

  protected next(item: ScheduleSummary) {
    return local.format(new Date(item.nextAt));
  }

  protected recurrence(item: ScheduleSummary) {
    if (item.weeklyZone) {
      const weekday = new Date(item.nextAt).toLocaleDateString('en', {
        weekday: 'long',
        timeZone: item.weeklyZone,
      });
      return 'Weekly on ' + weekday + ' · ' + item.weeklyZone;
    }
    return item.everySeconds === 3600
      ? 'Hourly'
      : item.everySeconds
        ? cadence(item.everySeconds)
        : 'Once';
  }

  // Disabling or removing a button otherwise sends keyboard focus outside the modal.
  private focus(selector: string) {
    afterNextRender(
      () => {
        if (this.open()) this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus();
      },
      { injector: this.injector },
    );
  }

  protected load() {
    this.open.set(true);
    if (this.loading() || this.stopping()) return;
    this.confirming.set('');
    this.stopped.set(false);
    this.stopError.set(false);
    this.failed.set(false);
    this.loading.set(true);
    this.http
      .get<ScheduleSummary[]>(schedulesUrl)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (entries) => {
          this.entries.set(entries);
          this.loading.set(false);
          this.focus('[data-refresh]');
        },
        error: () => {
          this.failed.set(true);
          this.loading.set(false);
          this.focus('[data-refresh]');
        },
      });
  }

  protected confirm(id: string) {
    const previous = this.confirming();
    this.confirming.set(id);
    this.focus(id ? '[data-keep]' : '[data-stop="' + previous + '"]');
    this.stopError.set(false);
    this.stopped.set(false);
  }

  protected stop(id: string) {
    if (this.stopping() || id !== this.confirming()) return;
    this.stopping.set(true);
    this.stopError.set(false);
    const removed = () => {
      this.entries.update((rows) => rows.filter((row) => row.id !== id));
      this.confirming.set('');
      this.focus('[data-refresh]');
      this.stopping.set(false);
      this.stopped.set(true);
    };
    this.http
      .delete(schedulesUrl + '/' + id)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: removed,
        error: (error: HttpErrorResponse) => {
          if (error.status === 404) return removed();
          this.stopping.set(false);
          this.stopError.set(true);
          this.focus('[data-keep]');
        },
      });
  }
}
