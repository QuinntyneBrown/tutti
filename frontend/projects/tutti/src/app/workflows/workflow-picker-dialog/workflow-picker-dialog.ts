import { lifecycle } from '@tutti/components';
import { HttpClient } from '@angular/common/http';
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
import { firstValueFrom, forkJoin } from 'rxjs';
import { Button, Dialog, FormField, Skeleton, TextField } from '@tutti/components';
import {
  MAX_NESTING_DEPTH,
  hasLoop,
  nestedDepth,
  templatesUrl,
  type WorkflowDefinition,
  type WorkflowRun,
  type WorkflowSummary,
  type WorkflowTemplate,
  type WorkflowTemplateSummary,
} from '../workflow';

const workflowsUrl = '/api/workflows';

export interface PickedWorkflow {
  definition: WorkflowDefinition;
  templateId?: string;
}

@Component({
  selector: 'app-workflow-picker-dialog',
  imports: [Button, Dialog, FormField, Skeleton, TextField],
  templateUrl: './workflow-picker-dialog.html',
  styleUrl: './workflow-picker-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowPickerDialog {
  protected readonly lifecycle = lifecycle;
  private readonly http = inject(HttpClient);
  private readonly destroy = inject(DestroyRef);
  private version = 0;

  readonly open = input(false);
  readonly replacing = input(false);
  readonly cancel = output<void>();
  readonly choose = output<PickedWorkflow>();

  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly query = signal('');
  protected readonly error = signal('');
  protected readonly templates = signal<WorkflowTemplateSummary[]>([]);
  protected readonly runs = signal<WorkflowSummary[]>([]);

  protected readonly filteredTemplates = computed(() => {
    const q = this.query().trim().toLowerCase();
    return q ? this.templates().filter((t) => t.title.toLowerCase().includes(q)) : this.templates();
  });

  protected readonly filteredRuns = computed(() => {
    const q = this.query().trim().toLowerCase();
    return q ? this.runs().filter((r) => r.title.toLowerCase().includes(q)) : this.runs();
  });

  protected readonly empty = computed(() => !this.templates().length && !this.runs().length);
  protected readonly noMatches = computed(
    () => !this.empty() && !this.filteredTemplates().length && !this.filteredRuns().length,
  );

  constructor() {
    effect(() => {
      if (this.open()) {
        this.query.set('');
        this.error.set('');
        this.load();
      }
    });
  }

  protected load(): void {
    const current = ++this.version;
    this.loading.set(true);
    this.error.set('');
    forkJoin({
      templates: this.http.get<WorkflowTemplateSummary[]>(templatesUrl),
      runs: this.http.get<WorkflowSummary[]>(workflowsUrl),
    })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: ({ templates, runs }) => {
          if (current !== this.version) return;
          this.templates.set(templates);
          this.runs.set(runs);
          this.loading.set(false);
        },
        error: () => {
          if (current !== this.version) return;
          this.loading.set(false);
          this.error.set('Couldn’t load workflows.');
        },
      });
  }

  protected async pickTemplate(item: WorkflowTemplateSummary): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const full = await firstValueFrom(
        this.http.get<WorkflowTemplate>(templatesUrl + '/' + encodeURIComponent(item.id)),
      );
      this.emitIfValid(full.definition, full.id);
    } catch {
      this.error.set('Couldn’t load that template. Try again.');
    } finally {
      this.busy.set(false);
    }
  }

  protected async pickRun(item: WorkflowSummary): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const full = await firstValueFrom(
        this.http.get<WorkflowRun>(workflowsUrl + '/' + encodeURIComponent(item.id)),
      );
      this.emitIfValid(full.source ?? full.definition);
    } catch {
      this.error.set('Couldn’t load that workflow. Try again.');
    } finally {
      this.busy.set(false);
    }
  }

  private emitIfValid(definition: WorkflowDefinition, templateId?: string): void {
    if (hasLoop(definition)) {
      this.error.set('Workflows with a loop cannot be nested inside another workflow.');
      return;
    }
    if (nestedDepth(definition) >= MAX_NESTING_DEPTH) {
      this.error.set(`Nest workflows at most ${MAX_NESTING_DEPTH} levels deep.`);
      return;
    }
    this.choose.emit({ definition, templateId });
  }

  protected close(): void {
    if (this.busy()) return;
    this.cancel.emit();
  }
}
