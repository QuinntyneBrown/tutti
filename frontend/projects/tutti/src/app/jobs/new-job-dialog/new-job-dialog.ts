import { ComputerTarget } from '../../computer-target/computer-target';
import { GitHubRepositories } from '../../core/github-repositories';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  DestroyRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  model,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { schedulesUrl, scheduleFailure } from '../../scheduling/schedule';
import { ScheduleFields } from '../../scheduling/schedule-fields/schedule-fields';
import { Router } from '@angular/router';
import {
  Button,
  Dialog,
  DialogFooter,
  DialogHeaderAction,
  Form,
  FormField,
  FormRow,
  InlineMessage,
  JobPicker,
  SegmentedControl,
  Icon,
  Switch,
  TagInput,
  TextField,
  RepositoryPicker,
  Textarea,
  ToastService,
  type SegmentedValue,
} from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import {
  jobTemplatesUrl,
  templatedJobUrl,
  toVirtualCard,
  type JobTemplate,
  type JobTemplateDefinition,
} from '../job-template';
import { JobTemplateFiles } from '../job-template-files';
import {
  parameterGroups,
  parameterProblem,
  parameterTokens,
  renameReferences,
  type ParameterLaunch,
  type ParameterProblem,
  type ParameterRename,
} from '../../workflows/parameters';
import { wizardQuestions } from '../../workflows/wizard';
import type { WorkflowParameter } from '../../workflows/workflow';
import { WorkflowParameterDialog } from '../../workflows/workflow-parameter-dialog/workflow-parameter-dialog';
import { WorkflowParametersEditor } from '../../workflows/workflow-parameters-editor/workflow-parameters-editor';
import { WorkflowWizard } from '../../workflows/workflow-wizard/workflow-wizard';
import {
  WorkflowWizardConfig,
  type WizardChanges,
} from '../../workflows/workflow-wizard-config/workflow-wizard-config';
import { JobMetadataGenerator, type GeneratedMetadata } from '../../core/job-metadata-generator';
import { JobDraftStore, type JobDraftValue } from '../../core/job-draft-store';
import { unavailableCapabilities } from '../../core/job-view';
import {
  EXECUTION_PLACEMENT_OPTIONS,
  isExecutionPlacement,
  placementFlags,
  placementOf,
  type ExecutionPlacement,
} from '../../core/execution-placement';
import { MODEL_TIER_OPTIONS, isModelTier, type ModelTier } from '../../core/model-tiers';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import type { JobDetail } from '../../core/job-detail-store';
import { runsAfter, prerequisites, dependencyError } from '../../core/runs-after';

export type Field = 'title' | 'prompt' | 'modelTier' | 'repo' | 'ref' | 'caps' | 'deps' | 'priority' | 'attempts' | 'push';

interface Submitted {
  jobId: string;
  status: string;
  deduplicated: boolean;
}

/** Maps an API error key (L2-020, L2-312) to the field it belongs to. */
export function fieldOf(key: string): Field | null {
  if (key === 'title' || key === 'prompt' || key === 'priority' || key === 'modelTier') return key;
  if (key === 'repository' || key === 'repository.url') return 'repo';
  if (key === 'repository.ref') return 'ref';
  if (key.startsWith('requiredCapabilities')) return 'caps';
  if (key === 'dependencyTrigger' || key.startsWith('dependsOn')) return 'deps';
  if (key === 'maxAttempts') return 'attempts';
  if (key === 'pushBranch') return 'push';
  return null;
}

/**
 * New job (L2-037, MP New job dialog) on the library dialog and form controls. The draft lives
 * in `JobDraftStore`, so closing and reopening keeps it. Title and prompt are checked here (AC2);
 * everything else is checked by the API, whose field errors show next to their fields (AC3).
 * On 202 it closes and a toast links to the job (AC1). **Runs after** picks the jobs it depends on by
 * title (issue 060); failed and cancelled jobs are not offered, since the new job would be cancelled at once.
 */
@Component({
  selector: 'app-new-job-dialog',
  imports: [
    ScheduleFields,
    WorkflowParametersEditor,
    WorkflowWizardConfig,
    WorkflowParameterDialog,
    WorkflowWizard,
    Dialog,
    DialogFooter,
    DialogHeaderAction,
    Form,
    FormField,
    FormRow,
    TextField,
    RepositoryPicker,
    Textarea,
    SegmentedControl,
    ComputerTarget,
    TagInput,
    JobPicker,
    Icon,
    Switch,
    InlineMessage,
    Button,
  ],
  templateUrl: './new-job-dialog.html',
  styleUrl: './new-job-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewJobDialog {
  protected readonly repositories = inject(GitHubRepositories);
  private readonly http = inject(HttpClient);
  private readonly toasts = inject(ToastService);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly destroy = inject(DestroyRef);
  private readonly draft = inject(JobDraftStore);
  private readonly node = inject(NodeInfoStore);
  private readonly peers = inject(PeersStore);
  protected readonly waits = runsAfter(() => this.v().dependsOn, () => this.localOnly());

  readonly open = model(false);
  readonly source = input<JobDetail>();
  protected readonly trigger = signal('either');
  protected readonly mismatch = computed(() => {
    const status = this.source()?.status;
    return status === 'Cancelled' || (status === 'Failed' && this.trigger() === 'success')
      || (status === 'Succeeded' && this.trigger() === 'failure');
  });
  protected readonly schedule = viewChild(ScheduleFields);
  protected readonly scheduleError = signal('');
  protected readonly templateFiles = inject(JobTemplateFiles);
  protected readonly templateError = signal('');
  protected readonly savingTemplate = signal<'save' | 'update' | null>(null);
  protected readonly prompting = signal<false | 'form' | 'wizard'>(false);
  protected readonly configuring = signal(false);
  protected readonly paramProblem = signal<ParameterProblem | undefined>(undefined);
  protected readonly runError = signal('');
  protected readonly manualTitle = computed(() => this.metadata.manualTitle() || this.v().imported);
  protected readonly virtualCard = computed(() => [toVirtualCard(this.v().title, this.v().prompt)]);
  protected readonly groups = computed(() => parameterGroups(this.v().parameters, this.virtualCard(), 'Job'));
  protected readonly tokens = computed(() => parameterTokens(this.v().parameters));
  protected readonly questions = computed(() => wizardQuestions(this.v().parameters, this.virtualCard(), 'Job'));
  private pendingTemplateSave?: { action: 'save' | 'update'; id: string; revision: number; json: string };
  private pendingRun?: { key: string; body: Record<string, unknown> };

  protected readonly metadata = inject(JobMetadataGenerator);
  protected readonly generating = signal(false);
  protected readonly generationStatus = computed(() => {
    if (this.generating()) return 'Using Prompt API…';
    return {
      checking: 'Checking Prompt API availability…',
      available: 'Prompt API ready.',
      unavailable: 'Prompt API unavailable. Using local fallback.',
      downloadable: 'Download the browser model or use local fallback.',
      downloading: 'Downloading the browser model. Local fallback available.',
    }[this.metadata.state()];
  });

  private prefilledSourceId: string | null = null;

  constructor() {
    effect(() => {
      if (!this.open()) {
        this.scheduleError.set('');
        this.templateError.set('');
        this.paramProblem.set(undefined);
        this.prompting.set(false);
        this.configuring.set(false);
        this.runError.set('');
        this.expanded.set(false);
        this.errors.set({});
        this.failed.set(false);
        this.prefilledSourceId = null;
        this.pendingTemplateSave = undefined;
        this.pendingRun = undefined;
      } else {
        const source = this.source();
        if (source && this.prefilledSourceId !== source.jobId) {
          this.prefilledSourceId = source.jobId;
          const tier = source.draft.modelTier;
          untracked(() =>
            this.draft.update({
              modelTier: isModelTier(tier) ? tier : '',
              targetComputer: source.draft.targetComputer,
              localOnly: !!source.draft.localOnly,
              externalOnly: !source.draft.localOnly && !!source.draft.externalOnly,
            }),
          );
        }
        if (this.metadata.automatic()) void this.metadata.check();
      }
    });
  }

  protected readonly expanded = signal(false);

  protected readonly tierOptions = MODEL_TIER_OPTIONS;
  protected readonly placementOptions = EXECUTION_PLACEMENT_OPTIONS;
  protected readonly priorities = ['low', 'normal', 'high'];
  protected readonly attempts = [1, 2, 3, 4, 5];
  protected readonly v = this.draft.value;
  protected readonly localDependency = computed(() => {
    const source = this.source();
    if (source) return !!source.draft.localOnly;
    return this.waits.locked();
  });
  protected readonly localOnly = computed(() => this.v().localOnly || this.localDependency());
  protected readonly externalOnly = computed(() => !this.localDependency() && !this.v().localOnly && this.v().externalOnly);
  protected readonly placement = computed<ExecutionPlacement>(() =>
    this.localOnly() ? 'local' : placementOf(this.v()),
  );
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  protected readonly errors = signal<Partial<Record<Field, string>>>({});
  /** L2-037 AC4: picked capabilities that no eligible online computer has. */
  protected readonly capabilityWarning = computed(() => {
    const missing = unavailableCapabilities(
      this.v().capabilities,
      this.externalOnly() ? [] : (this.node.node()?.capabilities ?? []),
      this.localOnly() ? [] : this.peers.peers().filter(p => !this.v().targetComputer || p.nodeId === this.v().targetComputer?.nodeId),
    );
    if (missing.length && this.localOnly()) return `This computer needs ${missing.join(' and ')} to run the job.`;
    if (missing.length && this.externalOnly()) return `No other online computer has ${missing.join(' or ')}. The job will wait until one joins.`;
    return missing.length ? `No online computer has ${missing.join(' or ')}. The job will wait until one joins.` : '';
  });
  /** L2-032: the jobs this one can run after: any job that has not failed or been cancelled. */
  protected readonly errorCount = computed(() => Object.keys(this.errors()).length);
  protected readonly errorLead = computed(() => {
    const n = this.errorCount();
    return n === 1 ? '1 field needs attention' : `${n} fields need attention`;
  });

  protected set<K extends keyof JobDraftValue>(key: K, value: JobDraftValue[K]): void {
    this.draft.update({ [key]: value } as Partial<JobDraftValue>);
  }

  protected setChoice(key: 'priority', value: SegmentedValue | null): void {
    if (value !== null) this.set(key, String(value));
  }

  protected setModelTier(value: SegmentedValue | null): void {
    if (value === null) return;
    const raw = String(value);
    this.set('modelTier', isModelTier(raw) ? (raw as ModelTier) : '');
  }

  protected setPlacement(value: SegmentedValue | null): void {
    if (value === null || this.localDependency()) return;
    const raw = String(value);
    if (!isExecutionPlacement(raw)) return;
    this.draft.update(placementFlags(raw));
  }

  protected setAttempts(value: SegmentedValue | null): void {
    if (value !== null) this.set('maxAttempts', Number(value));
  }

  protected cancel(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected openFullEditor(): void {
    if (this.busy() || this.source()) return;
    const templateId = this.v().templateId;
    this.open.set(false);
    void this.router.navigate(templateId ? ['/jobs/editor', templateId] : ['/jobs/editor']);
  }

  protected editParameters(parameters: WorkflowParameter[]): void {
    this.paramProblem.set(undefined);
    this.templateError.set('');
    this.pendingTemplateSave = undefined;
    this.draft.update({ parameters });
  }

  protected renameParameter(change: ParameterRename): void {
    const prompt = renameReferences(this.virtualCard()[0], change);
    if (prompt !== this.v().prompt) this.draft.update({ prompt });
  }

  protected insertToken(name: string): void {
    const input = this.host.nativeElement.querySelector<HTMLTextAreaElement>('tutti-textarea textarea');
    if (!input || this.busy()) return;
    const token = `{{${name}}}`;
    const start = input.selectionStart ?? input.value.length;
    const end = input.selectionEnd ?? input.value.length;
    const next = input.value.slice(0, start) + token + input.value.slice(end);
    if (next.length > 65536) {
      this.paramProblem.set({ message: 'Keep the prompt within 65,536 characters.' });
      return;
    }
    const cursor = start + token.length;
    this.draft.update({ prompt: next });
    afterNextRender(
      () => {
        input.focus();
        input.setSelectionRange(cursor, cursor);
      },
      { injector: this.injector },
    );
  }

  protected applyWizard(changes: WizardChanges): void {
    const parameters = this.v().parameters.map((parameter) => ({
      ...parameter,
      wizard: changes.get(parameter),
    }));
    this.editParameters(parameters);
    this.configuring.set(false);
  }

  protected openWizardConfig(event: Event): void {
    if (event.currentTarget instanceof HTMLElement) event.currentTarget.focus({ preventScroll: true });
    this.configuring.set(true);
  }

  protected openWizardRun(event: Event): void {
    if (event.currentTarget instanceof HTMLElement) event.currentTarget.focus({ preventScroll: true });
    void this.submit(undefined, 'wizard');
  }

  protected closePrompting(): void {
    this.runError.set('');
    this.prompting.set(false);
  }

  protected downloadTemplate(): void {
    if (this.busy() || !this.validateDraftForTemplate()) return;
    this.templateFiles.downloadDraft(this.templateDefinition(this.v()));
  }

  protected async saveTemplate(action: 'save' | 'update'): Promise<void> {
    if (this.busy()) return;
    this.templateError.set('');
    if (!this.validateDraftForTemplate()) return;
    this.busy.set(true);
    this.savingTemplate.set(action);
    try {
      const value = this.v();
      let title = value.title.trim();
      if (!this.manualTitle()) {
        const generated = await this.metadata.generate(value.prompt);
        title = generated?.title ?? title;
      }
      const definition = this.templateDefinition({ ...value, title });
      const json = JSON.stringify(definition);
      const isUpdate = action === 'update' && !!value.templateId;
      const keyMatch =
        this.pendingTemplateSave &&
        this.pendingTemplateSave.action === action &&
        this.pendingTemplateSave.json === json;
      const id = keyMatch ? this.pendingTemplateSave!.id : isUpdate ? value.templateId! : crypto.randomUUID();
      const revision = keyMatch ? this.pendingTemplateSave!.revision : isUpdate ? (value.templateRevision ?? 0) : 0;
      this.pendingTemplateSave = { action, id, revision, json };

      const saved = await firstValueFrom(
        this.http.post<JobTemplate>(jobTemplatesUrl, { id, definition, revision }),
      );
      if (this.destroy.destroyed) return;
      this.pendingTemplateSave = undefined;
      this.draft.update({
        title: saved.definition.title,
        templateId: saved.id,
        templateRevision: saved.revision,
        imported: false,
      });
      this.toasts.show({ tone: 'success', title: isUpdate ? 'Template updated' : 'Template saved', text: saved.definition.title });
    } catch (err) {
      const message = err instanceof HttpErrorResponse ? err.error?.title : undefined;
      this.templateError.set(message || 'Couldn’t save the template. Try again.');
    } finally {
      this.savingTemplate.set(null);
      this.busy.set(false);
    }
  }

  private validateDraftForTemplate(): boolean {
    if (!this.localOnly() && this.v().targetComputer === null) return false;
    const value = this.v();
    const errors: Partial<Record<Field, string>> = {};
    if (this.manualTitle() && !value.title.trim()) errors.title = 'Enter a title for the job.';
    if (!value.prompt.trim()) errors.prompt = 'Tell the agent what to do.';
    this.errors.set(errors);
    if (Object.keys(errors).length) {
      this.focusFirstError();
      return false;
    }
    const issue = parameterProblem(this.groups(), this.virtualCard());
    if (issue) {
      this.paramProblem.set(issue);
      return false;
    }
    this.paramProblem.set(undefined);
    return true;
  }

  private templateDefinition(value: JobDraftValue): JobTemplateDefinition {
    const def: JobTemplateDefinition = {
      title: value.title.trim(),
      prompt: value.prompt,
      priority: value.priority,
      maxAttempts: value.maxAttempts,
      pushBranch: value.pushBranch,
    };
    if (value.modelTier) def.modelTier = value.modelTier;
    if (value.repositoryUrl.trim()) {
      const ref = value.repositoryRef.trim();
      def.repository = { url: value.repositoryUrl.trim(), ...(ref ? { ref } : {}) };
    }
    if (this.localOnly()) def.localOnly = true;
    else if (this.externalOnly()) def.externalOnly = true;
    if (def.externalOnly && value.targetComputer) def.targetComputer = value.targetComputer;
    if (value.capabilities.length) def.requiredCapabilities = value.capabilities;
    if (value.parameters.length) def.parameters = value.parameters;
    return def;
  }

  protected async submit(launch?: ParameterLaunch, mode: 'form' | 'wizard' = 'form'): Promise<void> {
    if (this.busy() || this.mismatch() || (!this.localOnly() && this.v().targetComputer === null)) return;
    this.scheduleError.set('');
    this.runError.set('');
    const timing = this.schedule()?.timing();
    if (timing === null) {
      if (this.prompting()) this.runError.set('Go back and choose a future date and time.');
      else this.focusFirstError();
      return;
    }
    const value = this.v();
    const errors: Partial<Record<Field, string>> = {};
    if (this.manualTitle() && !value.title.trim()) errors.title = 'Enter a title for the job.';
    if (!value.prompt.trim()) errors.prompt = 'Tell the agent what to do.';
    this.failed.set(false);
    this.errors.set(errors);
    if (Object.keys(errors).length) {
      this.focusFirstError();
      return;
    }

    const sourceId = this.source()?.jobId;
    if (!sourceId && value.parameters.length) {
      const issue = parameterProblem(this.groups(), this.virtualCard());
      if (issue) {
        this.paramProblem.set(issue);
        return;
      }
      this.paramProblem.set(undefined);
      if (!launch) {
        this.prompting.set(mode);
        return;
      }
    }

    this.busy.set(true);
    let generated: GeneratedMetadata | undefined;
    const promptForTitle = launch?.prompts[0] ?? value.prompt;
    if (!this.manualTitle()) {
      this.generating.set(this.metadata.state() === 'available');
      generated = await this.metadata.generate(promptForTitle);
      this.generating.set(false);
    }
    if (this.destroy.destroyed || sourceId !== this.source()?.jobId || this.mismatch()) {
      this.busy.set(false);
      return;
    }
    const title = generated?.title ?? value.title.trim();

    if (launch) {
      const jobTemplate = this.templateDefinition({ ...value, title });
      const payload: Record<string, unknown> = {
        values: launch.values,
        ...(value.templateId ? { templateId: value.templateId } : {}),
      };
      if (timing) {
        this.http.post(schedulesUrl, { ...timing, jobTemplate, ...payload }).subscribe({
          next: () => {
            this.busy.set(false);
            this.prompting.set(false);
            this.toasts.show({ tone: 'success', title: 'Job scheduled', text: title });
            this.draft.reset();
            this.open.set(false);
          },
          error: (err: HttpErrorResponse) => {
            this.busy.set(false);
            this.runError.set(scheduleFailure(err));
          },
        });
        return;
      }
      Object.assign(payload, prerequisites(value.dependsOn));
      const key = JSON.stringify([jobTemplate, payload]);
      if (this.pendingRun?.key !== key) this.pendingRun = { key, body: { definition: jobTemplate, ...payload } };
      this.http.post<Submitted>(templatedJobUrl, this.pendingRun.body).subscribe({
        next: (result) => {
          this.busy.set(false);
          this.prompting.set(false);
          this.pendingRun = undefined;
          this.toasts.show({
            tone: 'success',
            title: result.deduplicated ? 'Already queued - showing existing job' : 'Job queued',
            text: [`“${title}”`, generated?.source].filter(Boolean).join(' · '),
            action: 'View job',
            onAction: () => void this.router.navigate(['/jobs', result.jobId]),
          });
          this.draft.reset();
          this.open.set(false);
        },
        error: (err: HttpErrorResponse) => {
          this.busy.set(false);
          if (dependencyError(err)) {
            this.prompting.set(false);
            this.errors.set({ deps: dependencyError(err) });
            return;
          }
          this.runError.set((err.status === 400 && err.error?.title) || 'Couldn’t queue the job. Try again.');
        },
      });
      return;
    }

    const job = this.body({ ...value, title });
    if (timing) {
      this.http.post(schedulesUrl, { ...timing, job }).subscribe({
        next: () => {
          this.busy.set(false);
          this.toasts.show({ tone: 'success', title: 'Job scheduled', text: title });
          this.draft.reset();
          this.open.set(false);
        },
        error: (err: HttpErrorResponse) => {
          this.busy.set(false);
          this.scheduleError.set(scheduleFailure(err));
        },
      });
      return;
    }
    this.http.post<Submitted>('/api/jobs', job).subscribe({
      next: (result) => {
        this.busy.set(false);
        this.toasts.show({
          tone: 'success',
          title: result.deduplicated ? 'Already queued - showing existing job'
            : result.status === 'Cancelled' ? 'Follow-up skipped'
            : sourceId && result.status === 'Blocked' ? 'Waiting for the source job' : 'Job queued',
          text: [`“${title}”`, generated?.source].filter(Boolean).join(' · '),
          action: 'View job',
          onAction: () => void this.router.navigate(['/jobs', result.jobId]),
        });
        this.trigger.set('either');
        this.draft.reset();
        this.open.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        const fieldErrors = error.status === 400 ? serverErrors(error.error?.errors) : {};
        if (dependencyError(error)) fieldErrors.deps = dependencyError(error);
        if (generated?.title && fieldErrors.title) {
          fieldErrors.prompt = 'Could not use the generated title. Edit the prompt or enable manual titles in Settings.';
          delete fieldErrors.title;
        }
        if (Object.keys(fieldErrors).length) {
          if (Object.keys(fieldErrors).some(key => !['prompt', 'title', 'modelTier'].includes(key))) {
            this.expanded.set(true);
          }
          this.errors.set(fieldErrors);
          this.focusFirstError();
        } else {
          this.failed.set(true);
        }
      },
    });
  }

  private focusFirstError(): void {
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>('[role="dialog"] [aria-invalid="true"]')?.focus(),
      { injector: this.injector },
    );
  }

  private body(value: JobDraftValue) {
    const body: Record<string, unknown> = {
      title: value.title.trim(),
      prompt: value.prompt,
      priority: value.priority,
    };
    if (value.modelTier) body['modelTier'] = value.modelTier;
    if (value.repositoryUrl.trim()) {
      const ref = value.repositoryRef.trim();
      body['repository'] = { url: value.repositoryUrl.trim(), ...(ref ? { ref } : {}) };
    }
    if (this.localOnly()) body['localOnly'] = true;
    else if (this.externalOnly()) body['externalOnly'] = true;
    if (this.placement() === 'named') body['targetComputer'] = this.v().targetComputer;
    body['requiredCapabilities'] = value.capabilities;
    const source = this.source();
    if (source) {
      body['dependsOn'] = [source.jobId];
      body['dependencyTrigger'] = this.trigger();
    } else Object.assign(body, prerequisites(value.dependsOn));
    body['maxAttempts'] = value.maxAttempts;
    body['pushBranch'] = value.pushBranch;
    return body;
  }
}

function serverErrors(raw: unknown): Partial<Record<Field, string>> {
  const out: Partial<Record<Field, string>> = {};
  if (raw && typeof raw === 'object') {
    for (const [key, messages] of Object.entries(raw as Record<string, string[]>)) {
      const field = fieldOf(key);
      if (field && !out[field]) out[field] = Array.isArray(messages) ? messages.join(' ') : String(messages);
    }
  }
  return out;
}
