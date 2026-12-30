import { ComputerTarget } from '../../computer-target/computer-target';
import { PromptReader } from '../prompt-reader/prompt-reader';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import {
  Button,
  Dialog,
  DialogFooter,
  EmptyState,
  FormField,
  FormRow,
  FullScreenToggle,
  Icon,
  InlineMessage,
  JobPicker,
  Lockup,
  RepositoryPicker,
  SegmentedControl,
  Skeleton,
  Splitter,
  Switch,
  TagInput,
  TextField,
  ThemeToggle,
  ToastService,
  type SegmentedValue,
} from '@tutti/components';
import { firstValueFrom } from 'rxjs';
import { FactoryStore } from '../../core/factory-store';
import { GitHubRepositories } from '../../core/github-repositories';
import { JobDraftStore, type JobDraftValue } from '../../core/job-draft-store';
import { JobMetadataGenerator, type GeneratedMetadata } from '../../core/job-metadata-generator';
import { unavailableCapabilities } from '../../core/job-view';
import { runsAfter, prerequisites, dependencyError } from '../../core/runs-after';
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
import { scheduleFailure, schedulesUrl } from '../../scheduling/schedule';
import { ScheduleFields } from '../../scheduling/schedule-fields/schedule-fields';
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
import { NanoDraft, type Availability } from '../../workflows/workflow-text-editor/nano';
import { WorkflowWizard } from '../../workflows/workflow-wizard/workflow-wizard';
import {
  WorkflowWizardConfig,
  type WizardChanges,
} from '../../workflows/workflow-wizard-config/workflow-wizard-config';
import { JobMonacoEditor } from '../job-monaco-editor/job-monaco-editor';
import {
  jobTemplatesUrl,
  templatedJobUrl,
  toVirtualCard,
  type JobTemplate,
  type JobTemplateDefinition,
  type JobTemplateSummary,
} from '../job-template';
import { JobTemplateFiles } from '../job-template-files';
import {
  DEFAULT_TEMPLATE_FILTERS,
  filterAndSortTemplates,
  parseTemplateFilterParams,
  toTemplateQueryParams,
  type JobTemplateFilterState,
} from '../job-template-filters';
import { JobTemplateList } from '../job-template-list/job-template-list';

type EditorMode = 'prompt' | 'json';
type MobilePane = 'list' | 'editor';
type Field = 'title' | 'prompt' | 'modelTier' | 'repo' | 'ref' | 'caps' | 'deps' | 'priority' | 'attempts' | 'push';

interface Submitted {
  jobId: string;
  status: string;
  deduplicated: boolean;
}

const VALID_PRIORITIES = new Set(['low', 'normal', 'high']);

/**
 * Full-page master-detail job editor (L2-319): resizable split workspace on desktop (>= 992px),
 * pane switcher on narrow screens, CDK virtual-scrollable filterable template list, Monaco Editor
 * in Prompt and JSON modes, full job/template lifecycle, and deep-linkable URLs.
 */
@Component({
  selector: 'app-job-editor-page',
  imports: [
    PromptReader,
    Button,
    Dialog,
    DialogFooter,
    EmptyState,
    FormField,
    FormRow,
    FullScreenToggle,
    Icon,
    InlineMessage,
    JobMonacoEditor,
    JobPicker,
    JobTemplateList,
    Lockup,
    RepositoryPicker,
    ScheduleFields,
    SegmentedControl,
    ComputerTarget,
    Skeleton,
    Splitter,
    Switch,
    TagInput,
    TextField,
    ThemeToggle,
    WorkflowParameterDialog,
    WorkflowParametersEditor,
    WorkflowWizard,
    WorkflowWizardConfig,
  ],
  templateUrl: './job-editor-page.html',
  styleUrl: './job-editor-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class JobEditorPage {
  protected readonly factory = inject(FactoryStore);
  protected readonly repositories = inject(GitHubRepositories);
  protected readonly templateFiles = inject(JobTemplateFiles);
  protected readonly metadata = inject(JobMetadataGenerator);

  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroy = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly toasts = inject(ToastService);
  private readonly draftStore = inject(JobDraftStore);
  private readonly node = inject(NodeInfoStore);
  private readonly peers = inject(PeersStore);
  protected readonly waits = runsAfter(() => this.draft().dependsOn, () => this.localOnly());

  private readonly monaco = viewChild(JobMonacoEditor);
  private readonly schedule = viewChild(ScheduleFields);
  private readonly nano = new NanoDraft();
  private nanoAbort?: AbortController;

  protected readonly masterWidth = signal(320);
  protected readonly mobilePane = signal<MobilePane>('editor');
  protected readonly mode = signal<EditorMode>('prompt');
  protected readonly modeOptions = [
    { value: 'prompt', label: 'Prompt' },
    { value: 'json', label: 'JSON' },
  ];
  protected readonly tierOptions = MODEL_TIER_OPTIONS;
  protected readonly priorities = ['low', 'normal', 'high'];
  protected readonly attempts = [1, 2, 3, 4, 5];

  // Master list state
  protected readonly templates = signal<JobTemplateSummary[]>([]);
  protected readonly listLoading = signal(true);
  protected readonly listError = signal(false);
  protected readonly filters = signal<JobTemplateFilterState>(
    parseTemplateFilterParams(this.route.snapshot.queryParamMap),
  );
  protected readonly filteredTemplates = computed(() =>
    filterAndSortTemplates(this.templates(), this.filters()),
  );

  // Route & context state
  protected readonly activeTemplateId = signal<string | null>(null);
  protected readonly detailLoading = signal(false);
  protected readonly notFound = signal(false);
  protected readonly detailError = signal('');
  protected readonly draft = signal<JobDraftValue>({ ...this.draftStore.value() });
  private readonly baseline = signal(snapshotOf(this.draftStore.value()));

  // JSON editor mode state
  protected readonly jsonText = signal('');
  protected readonly jsonError = signal('');
  private lastValidJson = '';

  // Validation & actions state
  protected readonly expanded = signal(false);
  protected readonly busy = signal(false);
  protected readonly savingTemplate = signal<'save' | 'update' | null>(null);
  protected readonly confirmingDelete = signal(false);
  protected readonly deleting = signal(false);
  protected readonly errors = signal<Partial<Record<Field, string>>>({});
  protected readonly actionError = signal('');
  protected readonly paramProblem = signal<ParameterProblem | undefined>(undefined);
  protected readonly scheduleError = signal('');
  protected readonly runError = signal('');
  protected readonly prompting = signal<false | 'form' | 'wizard'>(false);
  protected readonly configuring = signal(false);
  protected readonly generating = signal(false);

  // Dirty-navigation confirmation
  protected readonly pendingNav = signal<{
    commands: (string | number)[];
    preserveQuery: boolean;
    after?: () => void;
  } | null>(null);

  // Gemini Nano optional drafting in Prompt mode
  protected readonly nanoAvailable = signal<Availability | 'checking'>('unavailable');
  protected readonly nanoInstruction = signal('');
  protected readonly nanoBusy = signal(false);
  protected readonly nanoError = signal('');

  protected readonly dirty = computed(() => snapshotOf(this.draft()) !== this.baseline());
  protected readonly manualTitle = computed(() => this.metadata.manualTitle() || this.draft().imported);
  protected readonly virtualCard = computed(() => [toVirtualCard(this.draft().title, this.draft().prompt)]);
  protected readonly groups = computed(() =>
    parameterGroups(this.draft().parameters, this.virtualCard(), 'Job'),
  );
  protected readonly tokens = computed(() => parameterTokens(this.draft().parameters));
  protected readonly questions = computed(() =>
    wizardQuestions(this.draft().parameters, this.virtualCard(), 'Job'),
  );
  protected readonly promptCount = computed(() => this.draft().prompt.length.toLocaleString('en-US'));
  protected readonly localOnly = computed(() => {
    return this.draft().localOnly || this.waits.locked();
  });
  protected readonly externalOnly = computed(() => {
    return !this.waits.locked() && !this.draft().localOnly && this.draft().externalOnly;
  });
  protected readonly placement = computed<ExecutionPlacement>(() =>
    this.localOnly() ? 'local' : placementOf(this.draft()),
  );
  protected readonly placementOptions = EXECUTION_PLACEMENT_OPTIONS;
  protected readonly capabilityWarning = computed(() => {
    const missing = unavailableCapabilities(
      this.draft().capabilities,
      this.externalOnly() ? [] : (this.node.node()?.capabilities ?? []),
      this.localOnly() ? [] : this.peers.peers().filter(p => !this.draft().targetComputer || p.nodeId === this.draft().targetComputer?.nodeId),
    );
    if (!missing.length) return '';
    if (this.localOnly()) return `This computer needs ${missing.join(' and ')} to run the job.`;
    if (this.externalOnly()) return `No other online computer has ${missing.join(' or ')}. The job will wait until one joins.`;
    return `No online computer has ${missing.join(' or ')}. The job will wait until one joins.`;
  });

  private pendingTemplateSave?: { action: 'save' | 'update'; id: string; revision: number; json: string };
  private pendingRun?: { key: string; body: Record<string, unknown> };
  private suppressRouteLoadForId: string | null = null;
  private initialized = false;

  constructor() {
    this.loadTemplates();
    if (this.metadata.automatic()) void this.metadata.check();
    void this.nano.availability().then((state) => this.nanoAvailable.set(state));

    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroy)).subscribe((params) => {
      const parsed = parseTemplateFilterParams(params);
      if (JSON.stringify(parsed) !== JSON.stringify(this.filters())) {
        this.filters.set(parsed);
      }
    });

    this.route.paramMap.pipe(takeUntilDestroyed(this.destroy)).subscribe((params) => {
      const id = params.get('templateId');
      if (id && id === this.suppressRouteLoadForId) {
        this.suppressRouteLoadForId = null;
        this.activeTemplateId.set(id);
        return;
      }
      if (!this.initialized) {
        this.initialized = true;
        if (id) {
          this.activeTemplateId.set(id);
          void this.loadTemplateById(id);
        } else {
          this.activeTemplateId.set(null);
          const current = cloneDraft(this.draftStore.value());
          this.draft.set(current);
          this.baseline.set(snapshotOf(current));
          this.syncJsonFromDraft(current);
        }
        return;
      }
      if (id === this.activeTemplateId()) return;
      this.activeTemplateId.set(id);
      if (id) {
        void this.loadTemplateById(id);
      } else {
        const blank = cloneDraft(this.draftStore.value());
        this.draft.set(blank);
        this.baseline.set(snapshotOf(blank));
        this.notFound.set(false);
        this.detailError.set('');
        this.syncJsonFromDraft(blank);
      }
    });

    effect(() => {
      const next = this.draft();
      untracked(() => {
        if (!this.activeTemplateId()) {
          this.draftStore.update(next);
        }
      });
    });

    this.destroy.onDestroy(() => {
      this.nanoAbort?.abort();
    });
  }

  protected loadTemplates(): void {
    this.listLoading.set(true);
    this.listError.set(false);
    this.http
      .get<JobTemplateSummary[]>(jobTemplatesUrl)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (items) => {
          this.templates.set(items);
          this.listLoading.set(false);
        },
        error: () => {
          this.listError.set(true);
          this.listLoading.set(false);
        },
      });
  }

  protected updateFilters(next: JobTemplateFilterState): void {
    this.filters.set(next);
    void this.router.navigate([], {
      queryParams: toTemplateQueryParams(next),
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected clearFilters(): void {
    this.updateFilters(DEFAULT_TEMPLATE_FILTERS);
  }

  requestSelectTemplate(item: JobTemplateSummary): void {
    if (item.id === this.activeTemplateId()) {
      this.mobilePane.set('editor');
      return;
    }
    this.guardedNavigate(['/jobs/editor', item.id], true);
  }

  protected startNewDraft(): void {
    this.guardedNavigate(['/jobs/editor'], true, () => {
      this.draftStore.reset();
      this.resetToNewDraft();
    });
  }

  protected backToJobs(event: Event): void {
    event.preventDefault();
    this.guardedNavigate(['/jobs'], false);
  }

  protected cancelPendingNav(): void {
    this.pendingNav.set(null);
  }

  protected confirmDiscardNav(): void {
    const target = this.pendingNav();
    this.pendingNav.set(null);
    if (!target) return;
    this.baseline.set(snapshotOf(this.draft()));
    this.confirmingDelete.set(false);
    target.after?.();
    this.mobilePane.set('editor');
    void this.router.navigate(
      target.commands,
      target.preserveQuery ? { queryParamsHandling: 'preserve' } : undefined,
    );
  }

  protected async uploadTemplate(input: HTMLInputElement): Promise<void> {
    const def = await this.templateFiles.upload(input);
    if (!def || this.destroy.destroyed) return;
    const imported: JobDraftValue = {
      title: def.title ?? '',
      prompt: def.prompt ?? '',
      modelTier: isModelTier(def.modelTier) ? def.modelTier : '',
      repositoryUrl: def.repository?.url ?? '',
      repositoryRef: def.repository?.ref ?? 'main',
      priority: def.priority ?? 'normal',
      capabilities: [...(def.requiredCapabilities ?? [])],
      dependsOn: [],
      maxAttempts: def.maxAttempts ?? 3,
      pushBranch: def.pushBranch ?? false,
      targetComputer: def.targetComputer,
      localOnly: !!def.localOnly,
      externalOnly: !def.localOnly && !!def.externalOnly,
      parameters: def.parameters
        ? def.parameters.map((p) => ({ ...p, ...(p.wizard ? { wizard: { ...p.wizard } } : {}) }))
        : [],
      templateId: null,
      templateRevision: null,
      imported: true,
    };
    this.draftStore.update(imported);
    this.draft.set(imported);
    this.baseline.set(snapshotOf(imported));
    this.notFound.set(false);
    this.detailError.set('');
    this.syncJsonFromDraft(imported);
    this.activeTemplateId.set(null);
    this.mobilePane.set('editor');
    void this.router.navigate(['/jobs/editor'], { queryParamsHandling: 'preserve' });
  }

  protected set<K extends keyof JobDraftValue>(key: K, value: JobDraftValue[K]): void {
    this.actionError.set('');
    this.draft.update((current) => ({ ...current, [key]: value }));
    if (this.mode() === 'prompt') {
      this.syncJsonFromDraft(this.draft());
    }
  }

  protected setChoice(value: SegmentedValue | null): void {
    if (value !== null) this.set('priority', String(value));
  }

  protected setModelTier(value: SegmentedValue | null): void {
    if (value === null) return;
    const raw = String(value);
    this.set('modelTier', isModelTier(raw) ? (raw as ModelTier) : '');
  }

  protected setPlacement(value: SegmentedValue | null): void {
    if (value === null || this.waits.locked()) return;
    const raw = String(value);
    if (!isExecutionPlacement(raw)) return;
    this.actionError.set('');
    this.draft.update((current) => ({ ...current, ...placementFlags(raw) }));
    if (this.mode() === 'prompt') {
      this.syncJsonFromDraft(this.draft());
    }
  }

  protected setAttempts(value: SegmentedValue | null): void {
    if (value !== null) this.set('maxAttempts', Number(value));
  }

  protected setMode(next: SegmentedValue | null): void {
    if (next !== 'prompt' && next !== 'json') return;
    if (next === this.mode()) return;
    if (next === 'json') {
      this.syncJsonFromDraft(this.draft());
      this.mode.set('json');
      return;
    }
    if (this.jsonError()) return;
    this.mode.set('prompt');
  }

  protected onJsonEdit(text: string): void {
    this.jsonText.set(text);
    const result = parseTemplateJson(text, this.draft());
    if ('error' in result) {
      this.jsonError.set(result.error);
      return;
    }
    this.jsonError.set('');
    this.lastValidJson = text;
    this.draft.set(result.draft);
  }

  protected revertJson(): void {
    if (!this.lastValidJson) {
      this.syncJsonFromDraft(this.draft());
      return;
    }
    this.jsonText.set(this.lastValidJson);
    this.jsonError.set('');
  }

  protected editParameters(parameters: WorkflowParameter[]): void {
    this.paramProblem.set(undefined);
    this.actionError.set('');
    this.pendingTemplateSave = undefined;
    this.set('parameters', parameters);
  }

  protected renameParameter(change: ParameterRename): void {
    const prompt = renameReferences(this.virtualCard()[0], change);
    if (prompt !== this.draft().prompt) this.set('prompt', prompt);
  }

  protected insertToken(name: string): void {
    if (this.busy()) return;
    const token = `{{${name}}}`;
    const editor = this.monaco();
    if (editor) {
      editor.insertAtCursor(token);
      return;
    }
    this.set('prompt', this.draft().prompt + token);
  }

  protected async runNanoDraft(): Promise<void> {
    const instruction = this.nanoInstruction().trim();
    if (!instruction || this.nanoBusy()) return;
    const controller = new AbortController();
    this.nanoAbort = controller;
    this.nanoBusy.set(true);
    this.nanoError.set('');
    try {
      const text = await this.nano.request(instruction, controller.signal);
      if (controller.signal.aborted) return;
      if (!text.trim()) throw new Error('Empty draft');
      this.set('prompt', text);
    } catch {
      if (!controller.signal.aborted) this.nanoError.set('Couldn’t draft. Try again.');
    } finally {
      if (this.nanoAbort === controller) {
        this.nanoAbort = undefined;
        this.nanoBusy.set(false);
      }
    }
  }

  protected stopNanoDraft(): void {
    this.nanoAbort?.abort();
    this.nanoAbort = undefined;
    this.nanoBusy.set(false);
  }

  protected applyWizard(changes: WizardChanges): void {
    const parameters = this.draft().parameters.map((p) => ({
      ...p,
      wizard: changes.get(p),
    }));
    this.editParameters(parameters);
    this.configuring.set(false);
  }

  protected downloadTemplate(): void {
    if (this.busy() || this.jsonError() || !this.validateDraftForTemplate()) return;
    this.templateFiles.downloadDraft(this.templateDefinition(this.draft()));
  }

  protected async saveTemplate(action: 'save' | 'update'): Promise<void> {
    if (this.busy() || this.jsonError()) return;
    this.actionError.set('');
    if (!this.validateDraftForTemplate()) return;
    this.busy.set(true);
    this.savingTemplate.set(action);
    try {
      const value = this.draft();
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
      const id = keyMatch
        ? this.pendingTemplateSave!.id
        : isUpdate
          ? value.templateId!
          : crypto.randomUUID();
      const revision = keyMatch
        ? this.pendingTemplateSave!.revision
        : isUpdate
          ? (value.templateRevision ?? 0)
          : 0;
      this.pendingTemplateSave = { action, id, revision, json };

      const saved = await firstValueFrom(
        this.http.post<JobTemplate>(jobTemplatesUrl, { id, definition, revision }),
      );
      if (this.destroy.destroyed) return;
      this.pendingTemplateSave = undefined;

      const updated: JobDraftValue = {
        ...value,
        title: saved.definition.title,
        templateId: saved.id,
        templateRevision: saved.revision,
        imported: false,
      };
      this.draft.set(updated);
      this.baseline.set(snapshotOf(updated));
      this.syncJsonFromDraft(updated);
      this.activeTemplateId.set(saved.id);
      this.loadTemplates();
      if (!isUpdate) {
        this.suppressRouteLoadForId = saved.id;
        void this.router.navigate(['/jobs/editor', saved.id], {
          queryParamsHandling: 'preserve',
          replaceUrl: true,
        });
      }
      this.toasts.show({
        tone: 'success',
        title: isUpdate ? 'Template updated' : 'Template saved',
        text: saved.definition.title,
      });
    } catch (err) {
      const httpErr = err instanceof HttpErrorResponse ? err : undefined;
      if (httpErr?.status === 409) {
        this.loadTemplates();
        this.actionError.set('This template changed elsewhere. Refreshing the list.');
      } else {
        this.actionError.set(httpErr?.error?.title || 'Couldn’t save the template. Try again.');
      }
    } finally {
      this.savingTemplate.set(null);
      this.busy.set(false);
    }
  }

  protected async deleteTemplate(): Promise<void> {
    const id = this.draft().templateId;
    const revision = this.draft().templateRevision;
    if (!id || revision === null || this.deleting()) return;
    this.deleting.set(true);
    this.actionError.set('');
    try {
      await firstValueFrom(
        this.http.delete(`${jobTemplatesUrl}/${encodeURIComponent(id)}`, {
          params: { revision },
        }),
      );
      if (this.destroy.destroyed) return;
      this.confirmingDelete.set(false);
      this.templates.update((rows) => rows.filter((r) => r.id !== id));
      this.draftStore.reset();
      this.resetToNewDraft();
      this.toasts.show({ tone: 'success', title: 'Template deleted' });
      void this.router.navigate(['/jobs/editor'], { queryParamsHandling: 'preserve', replaceUrl: true });
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 409) {
        this.actionError.set('This template changed. Refreshing the list.');
        this.loadTemplates();
      } else {
        this.actionError.set('Couldn’t delete this template. Try again.');
      }
    } finally {
      this.deleting.set(false);
    }
  }

  protected openWizardRun(event: Event): void {
    if (event.currentTarget instanceof HTMLElement) event.currentTarget.focus({ preventScroll: true });
    void this.submit(undefined, 'wizard');
  }

  protected closePrompting(): void {
    this.runError.set('');
    this.prompting.set(false);
  }

  protected async submit(launch?: ParameterLaunch, mode: 'form' | 'wizard' = 'form'): Promise<void> {
    if (this.busy() || this.jsonError()) return;
    this.scheduleError.set('');
    this.runError.set('');
    this.actionError.set('');
    const timing = this.schedule()?.timing();
    if (timing === null) {
      if (this.prompting()) this.runError.set('Go back and choose a future date and time.');
      return;
    }
    if (!this.validateDraftForTemplate()) return;

    const value = this.draft();
    if (value.parameters.length && !launch) {
      this.prompting.set(mode);
      return;
    }

    this.busy.set(true);
    let generated: GeneratedMetadata | undefined;
    if (!this.manualTitle()) {
      this.generating.set(this.metadata.state() === 'available');
      generated = await this.metadata.generate(launch?.prompts[0] ?? value.prompt);
      this.generating.set(false);
    }
    if (this.destroy.destroyed) {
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
      if (this.pendingRun?.key !== key) {
        this.pendingRun = { key, body: { definition: jobTemplate, ...payload } };
      }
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

    const job: Record<string, unknown> = {
      title,
      prompt: value.prompt,
      priority: value.priority,
      requiredCapabilities: value.capabilities,
      maxAttempts: value.maxAttempts,
      pushBranch: value.pushBranch,
    };
    if (value.modelTier) job['modelTier'] = value.modelTier;
    if (value.repositoryUrl.trim()) {
      const ref = value.repositoryRef.trim();
      job['repository'] = { url: value.repositoryUrl.trim(), ...(ref ? { ref } : {}) };
    }
    if (this.localOnly()) job['localOnly'] = true;
    else if (this.externalOnly()) job['externalOnly'] = true;
    if (this.placement() === 'named') job['targetComputer'] = this.draft().targetComputer;
    Object.assign(job, prerequisites(value.dependsOn));

    if (timing) {
      this.http.post(schedulesUrl, { ...timing, job }).subscribe({
        next: () => {
          this.busy.set(false);
          this.toasts.show({ tone: 'success', title: 'Job scheduled', text: title });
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
          title: result.deduplicated ? 'Already queued - showing existing job' : 'Job queued',
          text: [`“${title}”`, generated?.source].filter(Boolean).join(' · '),
          action: 'View job',
          onAction: () => void this.router.navigate(['/jobs', result.jobId]),
        });
      },
      error: (err: HttpErrorResponse) => {
        this.busy.set(false);
        if (dependencyError(err)) {
          this.errors.set({ deps: dependencyError(err) });
          return;
        }
        this.actionError.set('The job wasn’t queued. Try again.');
      },
    });
  }

  protected retryLoadTemplate(): void {
    const id = this.activeTemplateId();
    if (id) void this.loadTemplateById(id);
  }

  private async loadTemplateById(id: string): Promise<void> {
    this.detailLoading.set(true);
    this.notFound.set(false);
    this.detailError.set('');
    this.confirmingDelete.set(false);
    this.errors.set({});
    this.paramProblem.set(undefined);
    this.actionError.set('');
    try {
      const template = await firstValueFrom(
        this.http.get<JobTemplate>(`${jobTemplatesUrl}/${encodeURIComponent(id)}`),
      );
      if (this.destroy.destroyed || this.activeTemplateId() !== id) return;
      const loaded: JobDraftValue = {
        title: template.definition.title ?? '',
        prompt: template.definition.prompt ?? '',
        modelTier: isModelTier(template.definition.modelTier) ? template.definition.modelTier : '',
        repositoryUrl: template.definition.repository?.url ?? '',
        repositoryRef: template.definition.repository?.ref ?? 'main',
        priority: template.definition.priority ?? 'normal',
        capabilities: [...(template.definition.requiredCapabilities ?? [])],
        dependsOn: [],
        maxAttempts: template.definition.maxAttempts ?? 3,
        pushBranch: template.definition.pushBranch ?? false,
        targetComputer: template.definition.targetComputer,
        localOnly: !!template.definition.localOnly,
        externalOnly: !template.definition.localOnly && !!template.definition.externalOnly,
        parameters: template.definition.parameters
          ? template.definition.parameters.map((p) => ({
              ...p,
              ...(p.wizard ? { wizard: { ...p.wizard } } : {}),
            }))
          : [],
        templateId: template.id,
        templateRevision: template.revision,
        imported: false,
      };
      this.draft.set(loaded);
      this.baseline.set(snapshotOf(loaded));
      this.syncJsonFromDraft(loaded);
      this.mobilePane.set('editor');
    } catch (err) {
      if (this.destroy.destroyed || this.activeTemplateId() !== id) return;
      if (err instanceof HttpErrorResponse && err.status === 404) {
        this.notFound.set(true);
      } else {
        this.detailError.set('Couldn’t load this template. Try again.');
      }
    } finally {
      this.detailLoading.set(false);
    }
  }

  private guardedNavigate(
    commands: (string | number)[],
    preserveQuery: boolean,
    after?: () => void,
  ): void {
    if (this.dirty()) {
      this.pendingNav.set({ commands, preserveQuery, after });
      return;
    }
    after?.();
    this.mobilePane.set('editor');
    void this.router.navigate(commands, preserveQuery ? { queryParamsHandling: 'preserve' } : undefined);
  }

  private resetToNewDraft(): void {
    const empty: JobDraftValue = cloneDraft(this.draftStore.value());
    this.activeTemplateId.set(null);
    this.notFound.set(false);
    this.detailError.set('');
    this.confirmingDelete.set(false);
    this.errors.set({});
    this.paramProblem.set(undefined);
    this.actionError.set('');
    this.draft.set(empty);
    this.baseline.set(snapshotOf(empty));
    this.syncJsonFromDraft(empty);
  }

  private syncJsonFromDraft(value: JobDraftValue): void {
    const formatted = JSON.stringify(this.templateDefinition(value), null, 2);
    this.lastValidJson = formatted;
    this.jsonText.set(formatted);
    this.jsonError.set('');
  }

  private validateDraftForTemplate(): boolean {
    if (!this.localOnly() && this.draft().targetComputer === null) return false;
    const value = this.draft();
    const errors: Partial<Record<Field, string>> = {};
    if (this.manualTitle() && !value.title.trim()) errors.title = 'Enter a title for the job.';
    if (!value.prompt.trim()) errors.prompt = 'Tell the agent what to do.';
    this.errors.set(errors);
    if (Object.keys(errors).length) {
      afterNextRender(
        () => document.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus(),
        { injector: this.injector },
      );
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
    if (value.localOnly) def.localOnly = true;
    else if (value.externalOnly) def.externalOnly = true;
    if (def.externalOnly && value.targetComputer) def.targetComputer = value.targetComputer;
    if (value.capabilities.length) def.requiredCapabilities = value.capabilities;
    if (value.parameters.length) def.parameters = value.parameters;
    return def;
  }
}

function cloneDraft(v: JobDraftValue): JobDraftValue {
  return {
    ...v,
    capabilities: [...v.capabilities],
    dependsOn: [...v.dependsOn],
    parameters: v.parameters.map((p) => ({ ...p, ...(p.wizard ? { wizard: { ...p.wizard } } : {}) })),
  };
}

function snapshotOf(v: JobDraftValue): string {
  return JSON.stringify(v);
}

function parseTemplateJson(
  text: string,
  current: JobDraftValue,
): { draft: JobDraftValue } | { error: string } {
  let raw: unknown;
  try {
    raw = JSON.parse(text);
  } catch (err) {
    return { error: `Invalid JSON: ${err instanceof Error ? err.message : 'parse error'}` };
  }
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) {
    return { error: 'Invalid JSON: root value must be an object.' };
  }
  const obj = raw as Record<string, unknown>;
  if (typeof obj['title'] !== 'string') return { error: 'Invalid JSON: "title" must be a string.' };
  if (typeof obj['prompt'] !== 'string') return { error: 'Invalid JSON: "prompt" must be a string.' };
  if (obj['priority'] !== undefined && (typeof obj['priority'] !== 'string' || !VALID_PRIORITIES.has(obj['priority']))) {
    return { error: 'Invalid JSON: "priority" must be low, normal, or high.' };
  }
  if (obj['modelTier'] !== undefined && obj['modelTier'] !== null && obj['modelTier'] !== '' && !isModelTier(String(obj['modelTier']))) {
    return { error: 'Invalid JSON: "modelTier" must be frontier, deep-work, balanced, or fast.' };
  }
  if (obj['maxAttempts'] !== undefined && (typeof obj['maxAttempts'] !== 'number' || obj['maxAttempts'] < 1 || obj['maxAttempts'] > 5)) {
    return { error: 'Invalid JSON: "maxAttempts" must be a number from 1 to 5.' };
  }
  if (obj['parameters'] !== undefined && !Array.isArray(obj['parameters'])) {
    return { error: 'Invalid JSON: "parameters" must be an array.' };
  }
  const target = obj['targetComputer'] as JobTemplateDefinition['targetComputer'];
  if (target != null && (obj['externalOnly'] !== true || obj['localOnly'] === true ||
    typeof target.nodeId !== 'string' || !target.nodeId || typeof target.name !== 'string' || !target.name.trim())) {
    return { error: 'Invalid JSON: choose an external computer with a name and ID.' };
  }
  const repo = obj['repository'] && typeof obj['repository'] === 'object' ? (obj['repository'] as Record<string, unknown>) : undefined;
  return {
    draft: {
      ...current,
      title: obj['title'],
      prompt: obj['prompt'],
      priority: typeof obj['priority'] === 'string' ? obj['priority'] : current.priority,
      modelTier: isModelTier(obj['modelTier'] as string) ? (obj['modelTier'] as ModelTier) : '',
      maxAttempts: typeof obj['maxAttempts'] === 'number' ? obj['maxAttempts'] : current.maxAttempts,
      pushBranch: typeof obj['pushBranch'] === 'boolean' ? obj['pushBranch'] : current.pushBranch,
      localOnly: typeof obj['localOnly'] === 'boolean' ? obj['localOnly'] : false,
      targetComputer: target ?? undefined,
      externalOnly: typeof obj['externalOnly'] === 'boolean' && obj['localOnly'] !== true ? obj['externalOnly'] : false,
      repositoryUrl: typeof repo?.['url'] === 'string' ? repo['url'] : '',
      repositoryRef: typeof repo?.['ref'] === 'string' ? repo['ref'] : 'main',
      capabilities: Array.isArray(obj['requiredCapabilities'])
        ? obj['requiredCapabilities'].filter((c): c is string => typeof c === 'string')
        : [],
      parameters: Array.isArray(obj['parameters']) ? (obj['parameters'] as WorkflowParameter[]) : [],
    },
  };
}
