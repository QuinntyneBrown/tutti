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
  type JobOption,
  type SegmentedValue,
} from '@tutti/components';
import { JobMetadataGenerator, type GeneratedMetadata } from '../../core/job-metadata-generator';
import { JobDraftStore, type JobDraftValue } from '../../core/job-draft-store';
import { unavailableCapabilities } from '../../core/job-view';
import { MODEL_TIER_OPTIONS, isModelTier, modelTierLabel, type ModelTier } from '../../core/model-tiers';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import type { JobDetail } from '../../core/job-detail-store';
import { JobsStore } from '../../core/jobs-store';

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
    Dialog,
    DialogFooter,
    Form,
    FormField,
    FormRow,
    TextField,
    RepositoryPicker,
    Textarea,
    SegmentedControl,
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
  private readonly jobs = inject(JobsStore);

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
        this.expanded.set(false);
        this.errors.set({});
        this.failed.set(false);
        this.prefilledSourceId = null;
      } else {
        const source = this.source();
        if (source && this.prefilledSourceId !== source.jobId) {
          this.prefilledSourceId = source.jobId;
          const tier = source.draft.modelTier;
          untracked(() => this.draft.update({ modelTier: isModelTier(tier) ? tier : '' }));
        }
        if (this.metadata.automatic()) void this.metadata.check();
      }
    });
  }

  protected readonly expanded = signal(false);

  protected readonly tierOptions = MODEL_TIER_OPTIONS;
  protected readonly priorities = ['low', 'normal', 'high'];
  protected readonly attempts = [1, 2, 3, 4, 5];
  protected readonly v = this.draft.value;
  protected readonly localDependency = computed(() => {
    const source = this.source();
    if (source) return !!source.draft.localOnly;
    const ids = this.v().dependsOn;
    return ids.length > 0 && this.jobs.items().some(job => job.localOnly && ids.includes(job.jobId));
  });
  protected readonly localOnly = computed(() => this.v().localOnly || this.localDependency());
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  protected readonly errors = signal<Partial<Record<Field, string>>>({});
  /** L2-037 AC4: picked capabilities that no online computer has. */
  protected readonly capabilityWarning = computed(() => {
    const missing = unavailableCapabilities(this.v().capabilities, this.node.node()?.capabilities ?? [], this.localOnly() ? [] : this.peers.peers());
    if (missing.length && this.localOnly()) return `This computer needs ${missing.join(' and ')} to run the job.`;
    return missing.length ? `No online computer has ${missing.join(' or ')}. The job will wait until one joins.` : '';
  });
  /** L2-312 AC5: immediate warning when no eligible computer supports the selected model tier. */
  protected readonly tierWarning = computed(() => {
    const tier = this.v().modelTier;
    if (!tier) return '';
    const agentCap = this.v().capabilities.find((c) => c.startsWith('agent:') && !c.includes(':tier:'));
    const needed = agentCap ? `${agentCap}:tier:${tier}` : `tier:${tier}`;
    const missing = unavailableCapabilities([needed], this.node.node()?.capabilities ?? [], this.localOnly() ? [] : this.peers.peers());
    if (!missing.length) return '';
    const label = modelTierLabel(tier);
    if (agentCap) {
      const agent = agentCap.slice('agent:'.length);
      return this.localOnly()
        ? `This computer doesn't have ${agent} configured for the ${label} tier.`
        : `No online computer has ${agent} configured for the ${label} tier. The job will wait until one joins.`;
    }
    return this.localOnly()
      ? `This computer doesn't have a provider configured for the ${label} tier.`
      : `No online computer supports the ${label} tier. The job will wait until one joins.`;
  });
  /** L2-032: the jobs this one can run after: any job that has not failed or been cancelled. */
  protected readonly jobOptions = computed<JobOption[]>(() =>
    this.jobs
      .items()
      .filter((j) => j.status !== 'Failed' && j.status !== 'Cancelled' && (!j.localOnly || this.localOnly()))
      .map((j) => ({ id: j.jobId, title: j.title, status: j.status })),
  );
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

  protected setAttempts(value: SegmentedValue | null): void {
    if (value !== null) this.set('maxAttempts', Number(value));
  }

  protected cancel(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected async submit(): Promise<void> {
    if (this.busy() || this.mismatch()) return;
    this.scheduleError.set('');
    const timing = this.schedule()?.timing();
    if (timing === null) {
      this.focusFirstError();
      return;
    }
    const value = this.v();
    const errors: Partial<Record<Field, string>> = {};
    if (this.metadata.manualTitle() && !value.title.trim()) errors.title = 'Enter a title for the job.';
    if (!value.prompt.trim()) errors.prompt = 'Tell the agent what to do.';
    this.failed.set(false);
    this.errors.set(errors);
    if (Object.keys(errors).length) {
      this.focusFirstError();
      return;
    }

    const sourceId = this.source()?.jobId;
    this.busy.set(true);
    let generated: GeneratedMetadata | undefined;
    if (this.metadata.automatic()) {
      this.generating.set(this.metadata.state() === 'available');
      generated = await this.metadata.generate(value.prompt);
      this.generating.set(false);
    }
    if (this.destroy.destroyed || sourceId !== this.source()?.jobId || this.mismatch()) {
      this.busy.set(false);
      return;
    }
    const title = generated?.title ?? value.title.trim();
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
    body['requiredCapabilities'] = value.capabilities;
    const source = this.source();
    if (source) {
      body['dependsOn'] = [source.jobId];
      body['dependencyTrigger'] = this.trigger();
    } else if (value.dependsOn.length) body['dependsOn'] = value.dependsOn;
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
