import { EvaluationProgress } from '../../jobs/evaluation-progress/evaluation-progress';
import { lifecycle } from '@tutti/components';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Button, Icon, InlineMessage, Skeleton, TouchCard } from '@tutti/components';
import { Clock } from '../../core/clock';
import { named, progress, span } from '../../workflows/workflow-list';
import type { WorkflowRun } from '../../workflows/workflow';
import { WorkflowEmailSettings } from '../../workflows/workflow-email-settings/workflow-email-settings';
import { WorkflowNotices } from '../../workflows/workflow-notices/workflow-notices';
import { WorkflowPauseAction } from '../../workflows/workflow-pause-action/workflow-pause-action';
import { WorkflowTaskList } from '../../workflows/workflow-task-list/workflow-task-list';
import { runLook } from '../tablet-view';
import { runSteps } from './run-steps';
import { TabletWork } from '../tablet-work';

const EVERY = 3000;
const OVER = ['Succeeded', 'Failed', 'Cancelled', 'Completed with gaps'];

/** One run: what it asks of the owner first, then how far it is, step by step (L2-301 AC2 to AC4). */
@Component({
  selector: 'app-tablet-run',
  imports: [EvaluationProgress, Button, Icon, InlineMessage, RouterLink, Skeleton, TouchCard, WorkflowEmailSettings, WorkflowNotices, WorkflowPauseAction, WorkflowTaskList],
  templateUrl: './tablet-run.html',
  styleUrl: './tablet-run.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletRun {
  protected readonly lifecycle = lifecycle;
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly work = inject(TabletWork);
  private readonly now = inject(Clock).now;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private timer?: ReturnType<typeof setTimeout>;
  private version = 0;

  readonly id = input.required<string>();
  protected readonly run = signal<WorkflowRun | null>(null);
  protected readonly state = signal<'loading' | 'ready' | 'not-found' | 'error'>('loading');
  /** The run is known, but the node doesn't answer now. */
  protected readonly stale = signal(false);
  protected readonly email = signal(false);
  protected readonly dismissing = signal(false);
  protected readonly dismissFailed = signal(false);

  private readonly row = computed(() => this.work.rows().find((row) => row.id === this.id()));
  protected readonly title = computed(() => {
    const run = this.run();
    if (run) return named(run.definition.title).name;
    return { loading: 'Loading the workflow…', ready: '', 'not-found': 'Workflow not found', error: 'Couldn’t load the workflow' }[this.state()];
  });
  protected readonly look = computed(() => runLook(this.run()?.status ?? ''));
  protected readonly facts = computed(() => {
    const run = this.run();
    if (!run) return [];
    const row = this.row();
    const jobs = run.definition.cards.filter((card) => card.kind !== 'pause').length;
    const took = row?.took ?? (run.hasPendingWork ? this.now() - Date.parse(run.createdAt) : null);
    return [
      row ? progress(row) : `${jobs} ${jobs === 1 ? 'job' : 'jobs'}`,
      ...(took === null ? [] : [span(took)]),
    ];
  });
  protected readonly pauses = computed(() => {
    const run = this.run();
    const cards = run?.definition.cards ?? [];
    return (run?.pauses ?? [])
      .filter((pause) => pause.status === 'Paused')
      .map((pause) => {
        const card = cards.find((c) => c.id === pause.cardId);
        return {
          pause,
          title: card?.title ?? '',
          instructions: card?.prompt ?? '',
          decision: card?.decision,
          backTitle: cards.find((c) => c.id === card?.decision?.backTo)?.title ?? '',
        };
      });
  });
  /** Task lists that wait for the owner. */
  protected readonly reviews = computed(() =>
    (this.run()?.taskLists ?? []).filter((list) => list.state === 'Review' || list.held?.length),
  );
  protected readonly canDismiss = computed(() => this.run()?.status === 'Failed' && !!this.row()?.needsYou);
  protected readonly quiet = computed(() => !this.pauses().length && !this.reviews().length && this.run()?.status === 'Running');
  protected readonly steps = computed(() => runSteps(this.run()));

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.run.set(null);
        this.state.set('loading');
        this.email.set(false);
        this.dismissFailed.set(false);
        this.load();
      });
    });
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      this.version++;
    });
  }

  protected load(): void {
    clearTimeout(this.timer);
    const version = ++this.version;
    if (!this.run()) this.state.set('loading');
    this.http.get<WorkflowRun>(`/api/workflows/${encodeURIComponent(this.id())}`).subscribe({
      next: (run) => {
        if (version !== this.version) return;
        this.run.set(run);
        this.state.set('ready');
        this.stale.set(false);
        if (run.hasPendingWork || !OVER.includes(run.status)) this.again();
      },
      error: (error: HttpErrorResponse) => {
        if (version !== this.version) return;
        if (this.run() && (error.status === 0 || error.status >= 500)) {
          this.stale.set(true);
          this.again();
          return;
        }
        this.run.set(null);
        this.state.set(error.status === 404 ? 'not-found' : 'error');
      },
    });
  }

  private again(): void {
    this.timer = setTimeout(() => this.load(), EVERY);
  }

  /** The owner did something: show at once how the run goes on. */
  protected changed(): void {
    this.load();
    this.work.poll();
  }

  protected review(): void {
    this.host.querySelector<HTMLElement>('[data-review]')?.focus();
  }

  protected dismiss(): void {
    if (this.dismissing()) return;
    this.dismissing.set(true);
    this.dismissFailed.set(false);
    this.http.post(`/api/workflows/${encodeURIComponent(this.id())}/dismiss`, null).subscribe({
      next: () => {
        this.dismissing.set(false);
        this.work.poll();
        void this.router.navigate(['/tablet/workflows']);
      },
      error: () => {
        this.dismissing.set(false);
        this.dismissFailed.set(true);
      },
    });
  }
}
