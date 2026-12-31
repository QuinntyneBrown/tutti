import { lifecycle } from '@tutti/components';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Button, PageLayout } from '@tutti/components';
import { EMPTY, Subject, catchError, merge, switchMap, timer } from 'rxjs';
import { Clock } from '../../core/clock';

interface Card {
  controls?: {
    jobs: { id: string; title: string; status: string; canCancel: boolean; canRestart: boolean }[];
    restart: {
      requestId: string;
      jobId: string | null;
      state: string;
      baseline: string | null;
      replacement: string | null;
    } | null;
  };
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
  protected readonly lifecycle = lifecycle;
  private readonly route = inject(ActivatedRoute);
  private readonly params = toSignal(this.route.paramMap, { requireSync: true });
  protected readonly reportId = computed(() => this.params().get('id'));
  protected readonly report = computed(() =>
    this.cards()?.find((c) => c.runId === this.reportId()),
  );
  protected readonly tablet = this.route.snapshot.data['tablet'] === true;
  private readonly clock = inject(Clock);
  protected readonly retry = new Subject<void>();
  protected readonly error = signal(false);
  protected readonly cards = signal<Card[] | null>(null);
  protected readonly groups = computed(() => [
    {
      name: 'Active workflows',
      rows: this.cards()?.filter((c) => c.active || this.pending(c)) ?? [],
    },
    {
      name: 'Recently finished',
      rows: this.cards()?.filter((c) => !c.active && !this.pending(c)) ?? [],
    },
  ]);

  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private requestId = '';
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly editing = signal<string | null>(null);
  protected readonly selected = signal(false);
  protected readonly message = signal('');
  protected readonly mentionsTutti = computed(() => /\btutti\b/i.test(this.message()));
  protected readonly tutti = computed(() => this.mentionsTutti() || this.selected());

  protected pending(card: Card) {
    return ['Stopping', 'Repairing', 'Waiting'].includes(card.controls?.restart?.state ?? '');
  }

  protected base(card: Card) {
    return '/api/workflows/' + card.runId;
  }

  protected open(card: Card) {
    this.requestId = crypto.randomUUID();
    this.message.set('');
    this.selected.set(false);
    this.editing.set(card.runId);
    this.problem.set(null);
  }

  protected confirm(card: Card) {
    this.send(card, this.base(card) + '/restart', {
      requestId: this.requestId,
      message: this.message().trim(),
      tutti: this.tutti(),
    });
  }

  protected send(card: Card, path: string, body: object | null = null) {
    if (this.busy()) return;
    this.busy.set(true);
    this.problem.set(null);
    this.http
      .post(path, body, { timeout: 20000 })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          if (path.endsWith('/restart')) {
            this.editing.set(null);
            this.message.set('');
          }
          this.busy.set(false);
          this.retry.next();
        },
        error: () => {
          this.busy.set(false);
          this.problem.set(card.runId);
          this.retry.next();
        },
      });
  }

  constructor() {
    merge(timer(0, 30000), this.retry)
      .pipe(
        switchMap(() =>
          this.http
            .get<Card[]>('/api/workflows/report-cards?controls=true', { timeout: 20000 })
            .pipe(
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
        const editing = this.editing();
        if (editing) {
          const current = cards.find((card) => card.runId === editing);
          if (
            !current ||
            this.pending(current) ||
            current.controls?.restart?.state === 'Restarted'
          ) {
            this.editing.set(null);
            this.message.set('');
          }
        }
        this.error.set(false);
      });
  }

  protected stale(card: Card) {
    return card.active && this.clock.now() - Date.parse(card.updated) > 360000;
  }

  protected download(card: Card) {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(
      new Blob([JSON.stringify({ ...card, controls: undefined }, null, 2)], {
        type: 'application/json',
      }),
    );
    link.download = 'report-' + card.runId + '.json';
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }
}
