import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Button, InlineMessage, Skeleton } from '@tutti/components';
import type { TemplateImprovementsView, TemplateSuggestion } from '../workflow';

const fieldLabels: Record<TemplateSuggestion['field'], string> = {
  prompt: 'Prompt',
  pauseInstructions: 'Pause instructions',
  hint: 'Parameter hint',
  timeLimitSeconds: 'Time limit (s)',
};

/** Side-by-side review panel for template improvement suggestions (L2-343). */
@Component({
  selector: 'app-workflow-improvements',
  imports: [Button, InlineMessage, Skeleton],
  templateUrl: './workflow-improvements.html',
  styleUrl: './workflow-improvements.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowImprovements {
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);

  readonly runId = input.required<string>();
  readonly trigger = input(0);
  readonly openDraft = output<{ templateId: string; suggestions: TemplateSuggestion[] }>();

  protected readonly view = signal<TemplateImprovementsView | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly decisions = signal<ReadonlyMap<number, 'accepted' | 'dismissed'>>(new Map());
  protected readonly fieldLabels = fieldLabels;

  protected readonly active = computed(() => {
    const status = this.view()?.status;
    return status === 'Queued' || status === 'Running' || status === 'Blocked';
  });

  protected readonly accepted = computed(() => {
    const list = this.view()?.suggestions ?? [];
    const map = this.decisions();
    return list.filter((_, i) => map.get(i) === 'accepted');
  });

  private timer?: ReturnType<typeof setTimeout>;
  private lastTrigger = 0;

  constructor() {
    this.destroy.onDestroy(() => clearTimeout(this.timer));
    effect(() => {
      const id = this.runId();
      if (!id) return;
      this.load(id);
    });
    effect(() => {
      const count = this.trigger();
      if (count > this.lastTrigger) {
        this.lastTrigger = count;
        this.start();
      }
    });
  }

  private load(runId: string): void {
    clearTimeout(this.timer);
    this.http
      .get<TemplateImprovementsView>(`/api/workflows/${encodeURIComponent(runId)}/improvements`)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          this.view.set(data);
          this.error.set('');
          if (['Queued', 'Running', 'Blocked'].includes(data.status)) {
            this.timer = setTimeout(() => this.load(runId), 2000);
          }
        },
        error: (err: HttpErrorResponse) => {
          if (err.status !== 404) this.error.set(err.error?.title || 'Couldn’t load suggestions.');
        },
      });
  }

  protected start(): void {
    if (this.busy()) return;
    const runId = this.runId();
    this.busy.set(true);
    this.error.set('');
    this.decisions.set(new Map());
    this.http
      .post<TemplateImprovementsView>(`/api/workflows/${encodeURIComponent(runId)}/suggest-improvements`, {})
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          this.busy.set(false);
          this.view.set(data);
          if (['Queued', 'Running', 'Blocked'].includes(data.status)) {
            this.timer = setTimeout(() => this.load(runId), 2000);
          }
        },
        error: (err: HttpErrorResponse) => {
          this.busy.set(false);
          this.error.set(err.error?.title || 'Couldn’t start suggestion analysis.');
        },
      });
  }

  protected decide(index: number, state: 'accepted' | 'dismissed'): void {
    const next = new Map(this.decisions());
    next.set(index, state);
    this.decisions.set(next);
  }

  protected openAccepted(): void {
    const current = this.view();
    const chosen = this.accepted();
    if (!current || !chosen.length) return;
    this.openDraft.emit({ templateId: current.templateId, suggestions: chosen });
  }
}
