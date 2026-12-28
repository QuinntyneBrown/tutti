import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import {
  Button,
  Dialog,
  DialogFooter,
  DialogText,
  Dictate,
  Icon,
  InlineMessage,
  SegmentedControl,
  Textarea,
  TouchCard,
  type SegmentedValue,
} from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import type { JobDetail } from '../../core/job-detail-store';
import { JobMetadataGenerator, localMetadata } from '../../core/job-metadata-generator';
import { JobsStore, type JobSummary } from '../../core/jobs-store';
import { MODEL_TIER_OPTIONS, isModelTier, modelTierLabel, type ModelTier } from '../../core/model-tiers';
import {
  jobTemplatesUrl,
  templatedJobUrl,
  toVirtualCard,
  type JobTemplate,
  type JobTemplateSummary,
} from '../../jobs/job-template';
import { parameterGroups, type ParameterLaunch } from '../../workflows/parameters';
import { WorkflowParameterDialog } from '../../workflows/workflow-parameter-dialog/workflow-parameter-dialog';
import { TabletDraft } from '../tablet-draft';
import { repositoryTile, repositoryTiles } from '../tablet-view';
import { TabletWork } from '../tablet-work';

const MOST_AGAIN = 4;

/** Say or type what to do, choose where, and start it. The title comes from the text (L2-300). */
@Component({
  selector: 'app-tablet-new-job',
  imports: [
    Button,
    Dialog,
    DialogFooter,
    DialogText,
    Dictate,
    Icon,
    InlineMessage,
    SegmentedControl,
    Textarea,
    TouchCard,
    WorkflowParameterDialog,
  ],
  templateUrl: './tablet-new-job.html',
  styleUrl: './tablet-new-job.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletNewJob {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly destroy = inject(DestroyRef);
  private readonly metadata = inject(JobMetadataGenerator);
  private readonly jobs = inject(JobsStore);
  private readonly work = inject(TabletWork);
  private readonly dictate = viewChild.required(Dictate);
  private readonly text = viewChild.required(Textarea);
  protected readonly draft = inject(TabletDraft);

  protected readonly busy = signal(false);
  protected readonly missing = signal(false);
  protected readonly failed = signal('');
  protected readonly copying = signal('');
  protected readonly copyFailed = signal(false);
  protected readonly chosenTemplate = signal<JobTemplate | null>(null);
  protected readonly selectedTemplateTier = signal<ModelTier | ''>('');
  protected readonly openingTemplate = signal('');
  protected readonly startingTemplate = signal(false);
  protected readonly templateProblem = signal('');
  protected readonly templateStartError = signal('');
  /** The text before the owner began to speak. */
  private before = '';
  /** Words that arrive after the text was sent or replaced belong to nobody. */
  private listening = false;

  private readonly recent = computed(() =>
    [...this.jobs.items()].sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt)),
  );
  private readonly tiles = computed(() => repositoryTiles(this.recent(), this.draft.repository()));
  protected readonly repositories = computed(() => [
    { value: '', label: 'No repository' },
    ...this.tiles().map(({ key, label }) => ({ value: key, label })),
  ]);
  protected readonly tiers = MODEL_TIER_OPTIONS;
  protected readonly chosen = computed(() => this.draft.repository()?.key ?? '');
  /** Jobs that ended. Those that must stay on one computer are left to the full form, which can say so. */
  protected readonly again = computed(() => {
    const titles = new Set<string>();
    return this.recent()
      .filter((job) => job.completedAt && !job.localOnly && !titles.has(job.title) && titles.add(job.title))
      .slice(0, MOST_AGAIN)
      .map((job) => ({ job, detail: job.repository ? repositoryTile(job.repository).label : 'No repository' }));
  });
  protected readonly templateCards = computed(() =>
    this.work.jobTemplates().map((template) => ({
      template,
      detail: [
        template.parameterCount === 0
          ? 'No parameters'
          : template.parameterCount === 1
            ? '1 parameter'
            : `${template.parameterCount} parameters`,
        modelTierLabel(template.modelTier),
      ]
        .filter(Boolean)
        .join(' · '),
    })),
  );
  protected readonly templateCardList = computed(() => {
    const definition = this.chosenTemplate()?.definition;
    return definition ? [toVirtualCard(definition.title, definition.prompt)] : [];
  });
  protected readonly templateGroups = computed(() => {
    const definition = this.chosenTemplate()?.definition;
    return definition ? parameterGroups(definition.parameters ?? [], this.templateCardList(), 'Job') : [];
  });

  protected write(prompt: string): void {
    this.draft.prompt.set(prompt);
    if (prompt.trim()) this.missing.set(false);
  }

  protected listen(): void {
    this.before = this.draft.prompt().trimEnd();
    this.listening = true;
  }

  protected hear(said: string): void {
    if (this.listening) this.write([this.before, said].filter(Boolean).join(' '));
  }

  private stopListening(): void {
    this.listening = false;
    this.dictate().stop();
  }

  protected choose(key: SegmentedValue | null): void {
    this.draft.repository.set(this.tiles().find((tile) => tile.key === key) ?? null);
  }

  protected chooseTier(value: SegmentedValue | null): void {
    const raw = value == null ? '' : String(value);
    this.draft.modelTier.set(isModelTier(raw) ? raw : '');
  }

  protected async copy(job: JobSummary): Promise<void> {
    if (this.busy() || this.copying()) return;
    this.stopListening();
    this.copying.set(job.jobId);
    this.copyFailed.set(false);
    try {
      const { draft } = await firstValueFrom(this.http.get<JobDetail>(`/api/jobs/${encodeURIComponent(job.jobId)}`));
      this.write(draft.prompt);
      this.draft.modelTier.set(isModelTier(draft.modelTier) ? draft.modelTier : '');
      this.draft.repository.set(draft.repository ? repositoryTile(draft.repository) : null);
      if (!this.destroy.destroyed) this.text().focus();
    } catch {
      this.copyFailed.set(true);
    } finally {
      this.copying.set('');
    }
  }

  protected async askTemplate(summary: JobTemplateSummary): Promise<void> {
    if (this.busy() || this.openingTemplate()) return;
    this.stopListening();
    this.openingTemplate.set(summary.id);
    this.templateProblem.set('');
    try {
      const template = await firstValueFrom(
        this.http.get<JobTemplate>(`${jobTemplatesUrl}/${encodeURIComponent(summary.id)}`),
      );
      this.templateStartError.set('');
      this.selectedTemplateTier.set(isModelTier(template.definition.modelTier) ? template.definition.modelTier : '');
      this.chosenTemplate.set(template);
    } catch {
      this.templateProblem.set(`Couldn’t open “${summary.title}”. Try again.`);
    } finally {
      this.openingTemplate.set('');
    }
  }

  protected chooseTemplateTier(value: SegmentedValue | null): void {
    const raw = value == null ? '' : String(value);
    this.selectedTemplateTier.set(isModelTier(raw) ? raw : '');
  }

  protected closeTemplate(): void {
    if (!this.startingTemplate()) this.chosenTemplate.set(null);
  }

  protected async startTemplate(launch?: ParameterLaunch): Promise<void> {
    const template = this.chosenTemplate();
    if (!template || this.startingTemplate()) return;
    this.startingTemplate.set(true);
    this.templateStartError.set('');
    const tier = this.selectedTemplateTier();
    const definition = { ...template.definition, modelTier: tier || undefined };
    try {
      const { jobId } = await firstValueFrom(
        this.http.post<{ jobId: string }>(templatedJobUrl, {
          definition,
          templateId: template.id,
          ...(launch && { values: launch.values }),
        }),
      );
      this.chosenTemplate.set(null);
      this.work.poll();
      if (!this.destroy.destroyed) await this.router.navigate(['/tablet/jobs', jobId]);
    } catch (error) {
      const said = error instanceof HttpErrorResponse && error.status >= 400 && error.status < 500 ? error.error?.title : '';
      this.templateStartError.set(said || 'Couldn’t start the job. Try again.');
    } finally {
      this.startingTemplate.set(false);
    }
  }

  protected async start(): Promise<void> {
    if (this.busy()) return;
    this.stopListening();
    const prompt = this.draft.prompt().trim();
    this.failed.set('');
    this.missing.set(!prompt);
    if (!prompt) {
      this.text().focus();
      return;
    }
    this.busy.set(true);
    const repository = this.draft.repository();
    const modelTier = this.draft.modelTier();
    try {
      const { title } = { ...localMetadata(prompt), ...(await this.metadata.generate(prompt)) };
      const { jobId } = await firstValueFrom(
        this.http.post<{ jobId: string }>('/api/jobs', {
          title,
          prompt,
          priority: 'normal',
          ...(modelTier && { modelTier }),
          ...(repository && { repository: { url: repository.url, ...(repository.ref && { ref: repository.ref }) } }),
          requiredCapabilities: [],
          maxAttempts: 3,
          pushBranch: !!repository,
        }),
      );
      this.draft.reset();
      if (!this.destroy.destroyed) await this.router.navigate(['/tablet/jobs', jobId]);
    } catch (error) {
      this.failed.set(reasonOf(error));
    } finally {
      this.busy.set(false);
    }
  }
}

/** What the node says is wrong with the job, or that it didn't answer. */
function reasonOf(error: unknown): string {
  const body = error instanceof HttpErrorResponse && error.status === 400 ? error.error : null;
  const messages = Object.values((body?.errors ?? {}) as Record<string, string[] | string>).flat();
  return messages.join(' ') || body?.title || 'Tutti on this computer didn’t answer. Your text is still here. Try again.';
}
