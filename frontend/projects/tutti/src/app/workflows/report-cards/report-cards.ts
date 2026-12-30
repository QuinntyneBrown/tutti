import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Button, PageLayout } from '@tutti/components';
import { EMPTY, Subject, catchError, merge, switchMap, timer } from 'rxjs';
import { Clock } from '../../core/clock';

interface Card {
  runId: string;
  title: string;
  status: string;
  grade: string;
  summary: string;
  updated: string;
  active: boolean;
  completed: number;
  remaining: number;
  unassigned: number;
  cancelled: number;
  machines: {
    id: string;
    name: string;
    version: string | null;
    status: string;
    completed: number;
    remaining: number;
  }[];
  failures: {
    jobId: string;
    title: string;
    cause: string;
    machine: string;
    issue: number | null;
  }[];
}

@Component({
  selector: 'app-report-cards',
  imports: [Button, PageLayout, RouterLink, DatePipe, NgTemplateOutlet],
  templateUrl: './report-cards.html',
  styleUrl: './report-cards.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReportCards {
  protected readonly tablet = inject(ActivatedRoute).snapshot.data['tablet'] === true;
  private readonly clock = inject(Clock);
  protected readonly retry = new Subject<void>();
  protected readonly error = signal(false);
  protected readonly cards = signal<Card[] | null>(null);
  protected readonly groups = computed(() => [
    { name: 'Active workflows', rows: this.cards()?.filter((c) => c.active) ?? [] },
    { name: 'Recently finished', rows: this.cards()?.filter((c) => !c.active) ?? [] },
  ]);

  constructor() {
    const http = inject(HttpClient);
    merge(timer(0, 30000), this.retry)
      .pipe(
        switchMap(() =>
          http.get<Card[]>('/api/workflows/report-cards', { timeout: 20000 }).pipe(
            catchError(() => {
              this.error.set(true);
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((cards) => {
        this.cards.set(cards);
        this.error.set(false);
      });
  }

  protected stale(card: Card) {
    return card.active && this.clock.now() - Date.parse(card.updated) > 360000;
  }

  protected download(card: Card) {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(
      new Blob([JSON.stringify(card, null, 2)], { type: 'application/json' }),
    );
    link.download = 'report-' + card.runId + '.json';
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }
}
