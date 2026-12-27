import { HttpClient } from '@angular/common/http';
import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Button, Icon, Progress, RunStatus, Skeleton } from '@tutti/components';
import {
  byLastRun,
  fullDate,
  progress,
  relativeDay,
  sorted,
  span,
  type RunRow,
  type ScheduleRow,
  type TemplateRow,
} from '../workflow-list';

const DAY = 86_400_000;
const NEXT: Record<string, string> = {
  Paused: 'Open step',
  'Needs review': 'Review tasks',
  Failed: 'See what failed',
};

/** What needs the owner, what is running and what just finished (L2-295). */
@Component({
  selector: 'app-workflow-overview',
  imports: [Button, Icon, NgTemplateOutlet, Progress, RouterLink, RunStatus, Skeleton],
  templateUrl: './workflow-overview.html',
  styleUrl: './workflow-overview.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowOverview {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  /** Null until the list is read. */
  readonly runs = input.required<readonly RunRow[] | null>();
  readonly templates = input.required<readonly TemplateRow[] | null>();
  readonly schedules = input.required<readonly ScheduleRow[] | null>();
  /** The lists whose last read failed. */
  readonly failed = input.required<ReadonlySet<string>>();
  readonly go = output<'runs' | 'needs' | 'templates' | 'schedules'>();
  readonly retry = output<void>();
  readonly dismissed = output<string>();

  protected readonly dismissing = signal('');
  protected readonly problem = signal('');

  private readonly newest = computed(() =>
    sorted(this.runs() ?? [], { key: 'start', direction: 'desc' }, (run) => Date.parse(run.createdAt)),
  );
  protected readonly needs = computed(() => this.newest().filter((run) => run.needsYou));
  protected readonly running = computed(() =>
    this.newest().filter((run) => !run.needsYou && ['Running', 'Queued'].includes(run.status)),
  );
  protected readonly finished = computed(() => {
    const since = Date.now() - DAY;
    const ended = (this.runs() ?? []).filter(
      (run) =>
        ['Succeeded', 'Completed with gaps'].includes(run.status) &&
        !!run.endedAt &&
        Date.parse(run.endedAt) >= since,
    );
    return sorted(ended, { key: 'end', direction: 'desc' }, (run) => Date.parse(run.endedAt!)).slice(0, 5);
  });
  protected readonly again = computed(() => byLastRun(this.templates() ?? []).slice(0, 4));
  protected readonly next = computed(() =>
    sorted(this.schedules() ?? [], { key: 'next', direction: 'asc' }, (item) => Date.parse(item.nextAt)).slice(0, 3),
  );

  protected readonly day = relativeDay;
  protected readonly full = fullDate;
  protected readonly progress = progress;
  protected readonly span = span;

  protected step(run: RunRow): string {
    return NEXT[run.hasPauses ? 'Paused' : run.status] ?? 'Open run';
  }

  protected dismiss(run: RunRow): void {
    if (this.dismissing()) return;
    this.dismissing.set(run.id);
    this.problem.set('');
    this.http
      .post(`/api/workflows/${run.id}/dismiss`, null)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: () => {
          this.dismissing.set('');
          this.dismissed.emit(run.id);
          afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>('#overview-needs')?.focus(), {
            injector: this.injector,
          });
        },
        error: () => {
          this.dismissing.set('');
          this.problem.set(`Couldn’t dismiss “${run.name}”. Try again.`);
        },
      });
  }
}
