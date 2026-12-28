import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Button, Dialog, DialogFooter, DialogText, Icon, InlineMessage, SegmentedControl, Skeleton, TouchCard, type SegmentedValue } from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import { Clock } from '../../core/clock';
import { MODEL_TIER_OPTIONS, isModelTier, type ModelTier } from '../../core/model-tiers';
import { parameterGroups, type ParameterLaunch } from '../../workflows/parameters';
import { hasLoop, templatesUrl, type WorkflowRun, type WorkflowTemplate } from '../../workflows/workflow';
import { named, relativeDay, type TemplateRow } from '../../workflows/workflow-list';
import { WorkflowParameterDialog } from '../../workflows/workflow-parameter-dialog/workflow-parameter-dialog';
import { runDetail, runLook, type Look } from '../tablet-view';
import { TabletWork } from '../tablet-work';

const STEP = 8;
const EMPTY = {
  needs: 'Nothing needs you.',
  running: 'No workflow is running.',
  recent: 'No workflow has run yet.',
  start: 'No workflow is saved yet. Save one in the standard view.',
};
type Show = keyof typeof EMPTY;
const jobsOf = (count: number) => `${count} ${count === 1 ? 'job' : 'jobs'}`;

/** The runs that need the owner, run or ran, and the saved workflows to start (L2-301 AC1, AC5). */
@Component({
  selector: 'app-tablet-workflows',
  imports: [Button, Dialog, DialogFooter, DialogText, Icon, InlineMessage, RouterLink, SegmentedControl, Skeleton, TouchCard, WorkflowParameterDialog],
  templateUrl: './tablet-workflows.html',
  styleUrl: './tablet-workflows.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletWorkflows {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly now = inject(Clock).now;
  protected readonly work = inject(TabletWork);

  /** The choice in the address. */
  readonly show = input<string>();
  protected readonly filter = computed<Show>(() => {
    const show = this.show() ?? '';
    return show in EMPTY ? (show as Show) : this.work.needsYou().length ? 'needs' : 'running';
  });
  protected readonly most = linkedSignal({ source: this.filter, computation: () => STEP });
  protected readonly options = computed(() => [
    { value: 'needs', label: `Needs you ${this.work.needsYou().length}` },
    { value: 'running', label: `Running ${this.work.runningRuns().length}` },
    { value: 'recent', label: `Recent ${this.work.recentRuns().length}` },
    { value: 'start', label: `Start ${this.work.templates().length}` },
  ]);
  private readonly runs = computed(() => {
    switch (this.filter()) {
      case 'needs':
        return this.work.needsYou();
      case 'running':
        return this.work.runningRuns();
      case 'recent':
        return this.work.recentRuns();
      default:
        return [];
    }
  });
  protected readonly cards = computed(() =>
    this.runs().slice(0, this.most()).map((run) => ({ run, look: runLook(run.status), detail: runDetail(run, this.now()) })),
  );
  protected readonly saved = computed(() =>
    this.filter() === 'start'
      ? this.work.templates().slice(0, this.most()).map((row) => ({
          row,
          look: row.lastRun ? runLook(row.lastRun.status) : ({ icon: 'workflow', tone: 'quiet' } satisfies Look),
          detail: [
            jobsOf(row.count),
            row.lastRun ? `${row.lastRun.status} · ${relativeDay(row.lastRun.createdAt, new Date(this.now()))}` : 'Never run',
          ].join(' · '),
        }))
      : [],
  );
  protected readonly hasMore = computed(() => (this.filter() === 'start' ? this.work.templates() : this.runs()).length > this.most());
  protected readonly empty = computed(() => EMPTY[this.filter()]);

  /** The saved workflow that the owner is about to start. */
  protected readonly chosen = signal<WorkflowTemplate | null>(null);
  protected readonly tiers = MODEL_TIER_OPTIONS;
  protected readonly selectedTier = signal<ModelTier | ''>('');
  protected readonly opening = signal('');
  protected readonly starting = signal(false);
  protected readonly problem = signal('');
  protected readonly startError = signal('');
  protected readonly name = computed(() => named(this.chosen()?.definition.title ?? '').name);
  protected readonly size = computed(() => jobsOf(this.chosen()?.definition.cards.filter((card) => card.kind !== 'pause').length ?? 0));
  protected readonly groups = computed(() => {
    const definition = this.chosen()?.definition;
    return definition ? parameterGroups(definition.parameters ?? [], definition.cards) : [];
  });
  /** Kept while the same start is tried again, so that the node starts one run. */
  private request?: { key: string; id: string };

  protected choose(show: SegmentedValue | null): void {
    this.problem.set('');
    void this.router.navigate(['/tablet/workflows'], { queryParams: { show }, replaceUrl: true });
  }

  protected more(): void {
    this.most.update((most) => most + STEP);
  }

  /** Asks before it starts anything. */
  protected async ask(row: TemplateRow): Promise<void> {
    if (this.opening()) return;
    this.opening.set(row.id);
    this.problem.set('');
    try {
      const template = await firstValueFrom(this.http.get<WorkflowTemplate>(`${templatesUrl}/${encodeURIComponent(row.id)}`));
      if (hasLoop(template.definition)) this.problem.set(`“${row.name}” has a loop. Start it from the standard view.`);
      else if (!template.definition.cards.length) this.problem.set(`“${row.name}” has no steps yet. Finish it in the standard view.`);
      else {
        this.startError.set('');
        this.selectedTier.set(isModelTier(template.definition.modelTier) ? template.definition.modelTier : '');
        this.chosen.set(template);
      }
    } catch {
      this.problem.set(`Couldn’t open “${row.name}”. Try again.`);
    } finally {
      this.opening.set('');
    }
  }

  protected chooseTier(value: SegmentedValue | null): void {
    const raw = value == null ? '' : String(value);
    this.selectedTier.set(isModelTier(raw) ? raw : '');
  }

  protected close(): void {
    if (!this.starting()) this.chosen.set(null);
  }

  protected async start(launch?: ParameterLaunch): Promise<void> {
    const template = this.chosen();
    if (!template || this.starting()) return;
    this.starting.set(true);
    this.startError.set('');
    const tier = this.selectedTier();
    const key = JSON.stringify([template.id, template.revision, tier, launch?.values]);
    if (this.request?.key !== key) this.request = { key, id: crypto.randomUUID() };
    const definition = { ...template.definition, modelTier: tier || undefined };
    try {
      const run = await firstValueFrom(
        this.http.post<WorkflowRun>('/api/workflows', {
          id: this.request.id,
          definition,
          templateId: template.id,
          ...(launch && { values: launch.values }),
        }),
      );
      this.request = undefined;
      this.chosen.set(null);
      this.work.poll();
      if (!this.destroy.destroyed) await this.router.navigate(['/tablet/workflows', run.id]);
    } catch (error) {
      const said = error instanceof HttpErrorResponse && error.status >= 400 && error.status < 500 ? error.error?.title : '';
      this.startError.set(said || 'Couldn’t start the workflow. Try again.');
    } finally {
      this.starting.set(false);
    }
  }
}
