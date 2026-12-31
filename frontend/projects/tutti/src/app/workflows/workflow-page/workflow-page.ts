import { EvaluationProgress } from '../../jobs/evaluation-progress/evaluation-progress';
import { lifecycle } from '@tutti/components';
import { ComputerTarget } from '../../computer-target/computer-target';
import { PromptReader } from '../../jobs/prompt-reader/prompt-reader';
import { JobPicker, RunStatus } from '@tutti/components';
import { runsAfter, prerequisites, dependencyError } from '../../core/runs-after';
import { CancelJobDialog } from '../../jobs/cancel-job-dialog/cancel-job-dialog';
import { GitHubRepositories } from '../../core/github-repositories';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  Button,
  Checkbox,
  InlineMessage,
  FormField,
  Icon,
  IconButton,
  Maximizable,
  PageLayout,
  SegmentedControl,
  Select,
  Skeleton,
  TextField,
  RepositoryPicker,
  Textarea,
  type SegmentedValue,
} from '@tutti/components';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore, peerAgentSignIns } from '../../core/peers-store';
import { schedulesUrl, scheduleFailure } from '../../scheduling/schedule';
import { ScheduleFields } from '../../scheduling/schedule-fields/schedule-fields';
import { FactoryStore } from '../../core/factory-store';
import { JobMetadataGenerator } from '../../core/job-metadata-generator';
import {
  EXECUTION_PLACEMENT_OPTIONS,
  isExecutionPlacement,
  type TargetComputer,
  type ExecutionPlacement,
} from '../../core/execution-placement';
import { MODEL_TIERS, MODEL_TIER_OPTIONS, isModelTier, modelTierLabel, type ModelTier } from '../../core/model-tiers';
import { ArtifactList } from '../../jobs/artifact-list/artifact-list';
import { WorkflowConfirmation } from '../workflow-confirmation';
import { UploadedWorkflow, WorkflowFiles } from '../workflow-files';
import { WorkflowTaskList } from '../workflow-task-list/workflow-task-list';
import { WorkflowLimitsPanel } from '../workflow-limits/workflow-limits';
import { WorkflowNotices } from '../workflow-notices/workflow-notices';
import { WorkflowScore } from '../workflow-score/workflow-score';
import { WorkflowImprovements } from '../workflow-improvements/workflow-improvements';
import { WorkflowLoopStatus } from '../workflow-loop-status/workflow-loop-status';
import { capabilityName } from '../../core/job-access';
import { WorkflowAccessEditor } from '../workflow-access-editor/workflow-access-editor';
import { WorkflowDecisionEditor } from '../workflow-decision-editor/workflow-decision-editor';
import { WorkflowDecisions } from '../workflow-decisions/workflow-decisions';
import { WorkflowPauseAction } from '../workflow-pause-action/workflow-pause-action';
import { WorkflowEmailSettings } from '../workflow-email-settings/workflow-email-settings';
import { cadence, intervalError, resolveInterval } from '../interval';
import { WorkflowUnattended } from '../workflow-unattended/workflow-unattended';
import {
  WorkflowPickerDialog,
  type PickedWorkflow,
} from '../workflow-picker-dialog/workflow-picker-dialog';
import { WorkflowParameterDialog } from '../workflow-parameter-dialog/workflow-parameter-dialog';
import { WorkflowParametersEditor } from '../workflow-parameters-editor/workflow-parameters-editor';
import {
  WorkflowWizardConfig,
  type WizardChanges,
} from '../workflow-wizard-config/workflow-wizard-config';
import { wizardQuestions } from '../wizard';
import { WorkflowWizard } from '../workflow-wizard/workflow-wizard';
import {
  nestedParameters,
  renameReferences,
  renameWorkflowBindings,
  type ParameterRename,
  parameterGroups,
  parameterProblem,
  parameterTokens,
  type ParameterProblem,
  type ParameterLaunch,
} from '../parameters';
import { WorkflowCanvas } from '../workflow-canvas/workflow-canvas';
import {
  MAX_CARDS,
  MAX_TOTAL_CARDS,
  SuggestedTemplateDraft,
  applyTemplateSuggestions,
  arrange,
  cardType,
  checkLink,
  newCard,
  totalNestedCards,
  type JobCheck,
  type TemplateSuggestion,
  type WorkflowCard,
  type WorkflowCardType,
  type WorkflowParameter,
  type WorkflowDefinition,
  type WorkflowPolicy,
  type WorkflowRun,
  type WorkflowTemplate,
  templatesUrl,
  decisionProblem,
  tidyDecision,
  withLinkedFiles,
  withReachableDecisions,
  workflowCheckCommands,
} from '../workflow';

const url = '/api/workflows';
const date = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });
type Problem = {
  parameter?: ParameterProblem;
  nestedKey?: string;
  message: string;
  field?:
    | 'workflow'
    | 'title'
    | 'prompt'
    | 'repository'
    | 'interval'
    | 'parameter'
    | 'nested'
    | 'decision';
};
type Action = 'run' | 'save' | 'update';
type Submission = {
  id: string;
  definition: WorkflowDefinition;
  revision?: number;
  values?: ParameterLaunch['values'];
  templateId?: string;
};

@Component({
  selector: 'app-workflow-page',
  providers: [WorkflowFiles],
  imports: [
    EvaluationProgress,
    PromptReader,
    JobPicker,
    RunStatus,
    CancelJobDialog,
    Button,
    Checkbox,
    InlineMessage,
    FormField,
    FormField,
    Icon,
    IconButton,
    Maximizable,
    PageLayout,
    SegmentedControl,
    ComputerTarget,
    Select,
    Skeleton,
    TextField,
    RepositoryPicker,
    Textarea,
    RouterLink,
    ScheduleFields,
    WorkflowCanvas,
    WorkflowParametersEditor,
    WorkflowWizardConfig,
    WorkflowWizard,
    WorkflowParameterDialog,
    WorkflowPickerDialog,
    WorkflowLoopStatus,
    WorkflowAccessEditor,
    WorkflowDecisionEditor,
    WorkflowDecisions,
    WorkflowPauseAction,
    WorkflowEmailSettings,
    ArtifactList,
    WorkflowTaskList,
    WorkflowLimitsPanel,
    WorkflowNotices,
    WorkflowScore,
    WorkflowImprovements,
    WorkflowUnattended,
  ],
  styleUrl: './workflow-page.scss',
  templateUrl: './workflow-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowPage {
  protected readonly lifecycle = lifecycle;
  protected readonly repositories = inject(GitHubRepositories);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly activatedRoute = inject(ActivatedRoute);
  private readonly route = this.activatedRoute.snapshot;
  private readonly destroy = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly confirmation = inject(WorkflowConfirmation);
  private runId = this.route.paramMap.get('id');
  private readonly copyId = this.route.queryParamMap.get('from');
  protected readonly templateId = this.route.queryParamMap.get('template');
  private readonly pending = new Map<Action, { body: Submission; source: string }>();
  private refresh?: ReturnType<typeof setTimeout>;
  private intervalTimer?: ReturnType<typeof setTimeout>;
  private intervalVersion = 0;
  private requestVersion = 0;
  private focusedNestedKey?: { name: string; cardId?: number };

  protected readonly factory = inject(FactoryStore);
  protected readonly nodeInfo = inject(NodeInfoStore);
  protected readonly peersStore = inject(PeersStore);
  protected readonly files = inject(WorkflowFiles);
  protected readonly signInWarning = signal<string[]>([]);
  protected readonly suggestTrigger = signal(0);
  private pendingSignInLaunch?: { launch?: ParameterLaunch; mode: 'form' | 'wizard' };
  protected readonly metadata = inject(JobMetadataGenerator);
  protected readonly imported: boolean;
  protected readonly manualTitle = computed(() => this.imported || this.metadata.manualTitle());
  protected readonly schedule = viewChild(ScheduleFields);
  protected readonly canvas = viewChild(WorkflowCanvas);
  /** The graph, which can cover the window (L2-292). */
  protected readonly graph = viewChild(Maximizable);
  private readonly emailSettings = viewChild(WorkflowEmailSettings);
  protected readonly run = signal<WorkflowRun | undefined>(undefined);
  protected readonly completedJobs = computed(() => {
    const run = this.run();
    if (!run) return '';
    const tasks = run.taskLists?.flatMap((batch) => batch.tasks) ?? [];
    const subs = run.subRuns?.map((s) => `${s.runId}:${s.status}`) ?? [];
    return [
      ...run.jobs
        .concat(tasks as never)
        .filter((job) => job.jobId && ['Succeeded', 'Failed', 'Skipped'].includes(job.status))
        .map((job) => job.jobId),
      ...subs,
    ].join(',');
  });
  /** Finished: nothing runs, waits or needs the owner any more. */
  protected readonly finished = computed(() => {
    const run = this.run();
    return (
      !!run &&
      !run.hasPendingWork &&
      ['Succeeded', 'Completed with gaps', 'Failed', 'Cancelled'].includes(run.status)
    );
  });
  protected readonly loading = signal(false);
  protected readonly unavailable = signal('');
  protected readonly stale = signal(false);
  protected readonly template = signal<WorkflowTemplate | undefined>(undefined);
  protected readonly operation = signal<Action | undefined>(undefined);
  protected readonly busy = computed(
    () => !!this.operation() || this.files.active() === 'download',
  );
  protected readonly problem = signal<Problem | undefined>(undefined);
  protected readonly cards = signal<WorkflowCard[]>([newCard(1)]);
  protected readonly picking = signal<
    | false
    | { mode: 'add'; position?: { x: number; y: number } }
    | { mode: 'replace'; cardId: number }
  >(false);
  protected readonly replacingWorkflow = computed(() => {
    const state = this.picking();
    return state !== false && state.mode === 'replace';
  });
  protected readonly hasPauses = computed(() => this.cards().some((c) => c.kind === 'pause'));
  protected readonly hasWorkflows = computed(() => this.cards().some((c) => c.kind === 'workflow'));
  protected readonly hasNonJobSteps = computed(() => this.hasPauses() || this.hasWorkflows());
  protected readonly pauseOnly = computed(
    () => this.cards().length > 0 && this.cards().every((c) => c.kind === 'pause'),
  );
  protected readonly nonJobOnly = computed(
    () =>
      this.cards().length > 0 &&
      this.cards().every((c) => c.kind === 'pause' || c.kind === 'workflow'),
  );
  protected readonly pausedSubRuns = computed(
    () =>
      this.run()?.subRuns?.filter(
        (s) => !s.deferred && (s.status === 'Paused' || s.status === 'Needs review'),
      ) ?? [],
  );
  protected readonly actions = computed(() => {
    const run = this.run();
    return (
      run?.pauses
        ?.filter((p) => p.status === 'Paused')
        .map((pause) => ({
          pause,
          instructions: run.definition.cards.find((c) => c.id === pause.cardId)!.prompt,
          ...this.decisionOf(run.definition.cards, pause.cardId),
        })) ?? []
    );
  });
  private decisionOf(cards: WorkflowCard[], id: number) {
    const decision = cards.find((c) => c.id === id)?.decision;
    return { decision, backTitle: cards.find((c) => c.id === decision?.backTo)?.title ?? '' };
  }
  /** Pauses where something was decided (L2-286). */
  protected readonly decided = computed(() => {
    const run = this.run();
    return (run?.pauses ?? [])
      .filter((p) => p.decisions?.length)
      .map((p) => ({
        card: run!.definition.cards.find((c) => c.id === p.cardId)!,
        decisions: p.decisions!,
      }));
  });
  protected readonly selected = signal(1);
  protected readonly prompting = signal<false | 'form' | 'wizard'>(false);
  protected readonly parameters = signal<WorkflowParameter[]>([]);
  protected readonly configuring = signal(false);
  protected readonly allQuestions = computed(() =>
    wizardQuestions(this.parameters(), this.cards()),
  );
  protected readonly skipped = signal(new Set<number>());
  protected readonly runCards = computed(() => {
    const cards = this.cards();
    const skipped = this.skipped();
    if (!skipped.size) return cards;
    const byId = new Map(cards.map((c) => [c.id, c]));
    return cards
      .filter((c) => !skipped.has(c.id))
      .map((card) => {
        const reach = (from: number[]) => {
          const visited = new Set<number>();
          const found: number[] = [];
          const visit = (id: number) => {
            if (visited.has(id)) return;
            visited.add(id);
            if (skipped.has(id)) byId.get(id)?.after.forEach(visit);
            else found.push(id);
          };
          from.forEach(visit);
          return found;
        };
        return withLinkedFiles({
          ...card,
          after: reach(card.after),
          filesFrom: card.filesFrom && reach(card.filesFrom),
        });
      });
  });
  protected readonly runLoop = computed(() => this.runCards().some((c) => c.loop));
  protected readonly groups = computed(() => parameterGroups(this.parameters(), this.runCards()));
  protected readonly runQuestions = computed(() =>
    this.skipped().size ? wizardQuestions(this.parameters(), this.runCards()) : this.allQuestions(),
  );

  protected include(id: number, enabled: boolean): void {
    this.changed();
    const skipped = new Set(this.skipped());
    if (enabled) skipped.delete(id);
    else skipped.add(id);
    this.skipped.set(skipped);
  }
  protected readonly tokens = computed(() =>
    parameterTokens(this.parameters(), this.card()?.parameters),
  );
  protected readonly loop = computed(() => this.cards().find((c) => !!c.loop));
  protected readonly intervalSource = signal('Saved interval');
  protected readonly intervalState = signal<'idle' | 'checking' | 'error'>('idle');
  protected readonly intervalMessage = intervalError;
  protected readonly intervalHelp = computed(() => {
    const loop = this.loop()?.loop;
    if (this.intervalState() === 'checking') return 'Checking interval…';
    return loop?.seconds ? cadence(loop.seconds) + ' · ' + this.intervalSource() : '';
  });
  protected readonly failures = [
    { value: 'stop', label: 'Stop this branch' },
    { value: 'continue', label: 'Continue without it' },
    { value: 'repair', label: 'Try a repair job' },
  ];
  protected readonly nestedFailures = this.failures.slice(0, 2);
  protected readonly failureHelp = {
    continue: 'Later steps run and are told what is missing.',
    repair: 'One job gets the failure and this prompt. Its result takes this step’s place.',
  };
  protected chooseFailure(value: string): void {
    this.edit({ onFailure: value === 'continue' || value === 'repair' ? value : undefined });
  }

  protected readonly modes = [
    { value: 'auto', label: 'Automatically · up to 20' },
    { value: 'review', label: 'After review · up to 20' },
  ];
  protected readonly needsReview = computed(() =>
    this.run()?.taskLists?.some((b) => b.state === 'Review'),
  );
  protected readonly scopes = [
    { value: 'branch', label: 'Loop and downstream jobs' },
    { value: 'prompt', label: 'Loop prompt only' },
    { value: 'workflow', label: 'Entire workflow' },
  ];
  protected readonly card = computed(() => this.cards().find((c) => c.id === this.selected()));
  protected readonly pause = computed(() =>
    this.run()?.pauses?.find((p) => p.cardId === this.selected()),
  );
  protected readonly subRun = computed(() =>
    this.run()?.subRuns?.find((s) => s.cardId === this.selected()),
  );
  protected readonly nestedSpecs = computed(() => nestedParameters(this.card()?.workflow));
  protected readonly connecting = computed(() => {
    const from = this.cards().find((c) => c.id === this.canvas()?.from());
    return from ? cardType(from) + ' ' + from.id : '';
  });
  protected readonly others = computed(() => this.cards().filter((c) => c.id !== this.selected()));
  protected readonly title = signal('');
  protected readonly job = computed(() =>
    this.run()?.jobs.find((j) => j.cardId === this.selected()),
  );
  /** The jobs that the selected step's current one replaced when the run was resumed (L2-275). */
  protected readonly earlier = computed(() =>
    (this.run()?.resumes ?? [])
      .flatMap((r) => r.steps.map((s) => ({ ...s, at: date.format(new Date(r.at)) })))
      .filter((s) => s.cardId === this.selected())
      .reverse(),
  );
  protected readonly maxCards = MAX_CARDS;
  protected readonly source = computed(
    () =>
      ({
        checking: 'Checking Prompt API…',
        available: 'Prompt API ready.',
        unavailable: 'Prompt API unavailable. Using local fallback.',
        downloadable: 'Prompt API available to download.',
        downloading: 'Downloading the browser model.',
      })[this.metadata.state()],
  );

  constructor() {
    const info = this.router.currentNavigation()?.extras.info;
    this.imported = info instanceof UploadedWorkflow;
    if (info instanceof UploadedWorkflow) this.openDefinition(info.definition);
    else if (info instanceof SuggestedTemplateDraft) {
      this.template.set(info.template);
      this.origin = info.template.id;
      this.openDefinition(applyTemplateSuggestions(info.template.definition, info.suggestions));
    } else if (!this.runId && this.metadata.automatic()) void this.metadata.check();
    this.destroy.onDestroy(() => {
      clearTimeout(this.refresh);
      clearTimeout(this.intervalTimer);
    });
    this.activatedRoute.paramMap.pipe(takeUntilDestroyed(this.destroy)).subscribe((params) => {
      const nextId = params.get('id');
      if (nextId !== this.runId) {
        this.runId = nextId;
        this.run.set(undefined);
        this.load();
      }
    });
    if (!(info instanceof SuggestedTemplateDraft)) this.load();
  }

  /** The saved workflow that this draft came from, itself or through a run of it (L2-294). */
  private origin?: string;

  private openDefinition(definition: WorkflowDefinition): void {
    this.selectedWaits.set([]);
    this.targetComputer.set(definition.targetComputer);
    this.localOnly.set(!!definition.localOnly);
    this.externalOnly.set(!definition.localOnly && !!definition.externalOnly);
    this.requiredAgent.set(definition.requiredAgent);
    this.modelTier.set(isModelTier(definition.modelTier) ? definition.modelTier : undefined);
    this.policy.set(definition.unattended);
    this.parameters.set(definition.parameters ?? []);
    this.cards.set(definition.cards);
    this.selected.set(definition.cards[0].id);
    this.title.set(definition.title);
    if (!this.runId && this.loop() && !this.metadata.automatic()) void this.metadata.check();
  }

  protected load(poll = false): void {
    clearTimeout(this.refresh);
    const id = this.runId ?? this.templateId ?? this.copyId;
    if (!id) return;
    this.loading.set(!poll);
    this.unavailable.set('');
    const base = this.templateId && !this.runId ? templatesUrl : url;
    const version = ++this.requestVersion;
    const request = this.http.get<WorkflowRun | WorkflowTemplate>(base + '/' + encodeURIComponent(id));
    request.pipe(takeUntilDestroyed(this.destroy)).subscribe({
      next: (data) => {
        if (version !== this.requestVersion) return;
        this.loading.set(false);
        this.stale.set(false);
        let active = false;
        if ('revision' in data) this.template.set(data);
        else if (this.runId) {
          this.run.set(data);
          active =
            !!data.hasPendingWork ||
            ['Running', 'Queued', 'Needs review', 'Paused'].includes(data.status) ||
            !!data.pauses?.some((p) => p.status === 'Paused' || p.status === 'Blocked') ||
            !!data.subRuns?.some((s) =>
              ['Blocked', 'Queued', 'Running', 'Paused', 'Needs review'].includes(s.status),
            ) ||
            (!!data.schedule && !data.schedule.stopped);
        }
        if (!poll) {
          this.origin = 'revision' in data ? data.id : data.templateId;
          const definition =
            this.copyId && !this.runId && 'source' in data && data.source
              ? data.source
              : data.definition;
          this.openDefinition(definition);
          // On phones the placement controls can wrap and push the copied card below the fold.
          if (this.copyId && !this.runId) {
            afterNextRender(() => {
              this.host.nativeElement.querySelector('.workflow-card--selected')
                ?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            }, { injector: this.injector });
          }
          const first = this.actions()[0];
          if (first) this.selected.set(first.pause.cardId);
        }
        if (active) this.refresh = setTimeout(() => this.load(true), 3000);
      },
      error: (error: HttpErrorResponse) => {
        if (version !== this.requestVersion) return;
        this.loading.set(false);
        if (poll && this.run() && (error.status === 0 || error.status >= 500)) {
          this.stale.set(true);
          this.refresh = setTimeout(() => this.load(true), 3000);
          return;
        }
        this.unavailable.set(
          error.status === 404 ? 'Workflow not found.' : 'Couldn’t load workflows.',
        );
      },
    });
  }

  protected back(event: MouseEvent): void {
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    void this.router.navigateByUrl('/workflows');
  }

  protected review(): void {
    this.confirmation.dismiss();
    const heading = this.host.nativeElement.querySelector<HTMLElement>('[data-review]');
    heading?.focus({ preventScroll: true });
    heading?.scrollIntoView({ block: 'start' });
  }

  protected copy(): void {
    void this.router.navigate(['/workflows/new'], {
      queryParams: { from: this.run()?.schedule?.id ?? this.runId },
    });
  }

  protected suggestImprovements(): void {
    this.suggestTrigger.update((n) => n + 1);
  }

  protected openImprovedDraft(event: { templateId: string; suggestions: TemplateSuggestion[] }): void {
    this.http
      .get<WorkflowTemplate>(templatesUrl + '/' + encodeURIComponent(event.templateId))
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (loaded) => {
          void this.router.navigate(['/workflows/new'], {
            queryParams: { template: loaded.id },
            info: new SuggestedTemplateDraft(loaded, event.suggestions),
          });
        },
        error: () => {
          this.unavailable.set('Couldn’t open the template draft.');
        },
      });
  }

  protected readonly localOnly = signal(false);
  protected readonly externalOnly = signal(false);
  protected readonly targetComputer = signal<TargetComputer | null | undefined>(undefined);
  protected readonly placementOptions = EXECUTION_PLACEMENT_OPTIONS;
  protected readonly selectedWaits = signal<readonly string[]>([]);
  protected readonly waits = runsAfter(this.selectedWaits, this.localOnly);
  protected readonly placement = computed<ExecutionPlacement>(() =>
    this.localOnly() || this.waits.locked() ? 'local' : this.targetComputer() !== undefined ? 'named' : this.externalOnly() ? 'external' : 'default',
  );
  protected readonly confirming = signal(false);

  protected pickWaits(ids: readonly string[]): void {
    this.changed();
    this.selectedWaits.set(ids);
    this.waits.error.set('');
  }
  protected readonly requiredAgent = signal<'codex' | undefined>(undefined);
  protected readonly modelTier = signal<ModelTier | undefined>(undefined);
  protected readonly tierOptions = MODEL_TIER_OPTIONS;
  protected readonly cardTierOptions = computed(() => [
    { value: '', label: `Inherit (${modelTierLabel(this.modelTier()) || 'Default'})` },
    ...MODEL_TIERS.map((t) => ({ value: t.slug, label: t.label })),
  ]);
  protected readonly modelTierLabel = modelTierLabel;
  protected readonly policy = signal<WorkflowPolicy | undefined>(undefined);
  protected readonly preview = signal<{
    now: number;
    dependent: number;
    eligibleLater: number;
    cards: {
      id: number;
      title: string;
      after: number[];
      canStart: boolean;
      access: string;
      matrix: { id: string; name: string; reason: string; missing: string[] }[];
    }[];
  } | null>(null);
  protected readonly checking = signal(false);
  protected readonly previewError = signal('');
  private previewRevision = 0;

  protected choosePlacement(value: SegmentedValue | null): void {
    if (value === null || this.waits.locked()) return;
    const raw = String(value);
    if (!isExecutionPlacement(raw)) return;
    this.changed();
    this.localOnly.set(raw === 'local');
    this.externalOnly.set(raw === 'external' || raw === 'named');
    this.targetComputer.set(raw === 'named' ? null : undefined);
  }

  protected chooseComputer(target: TargetComputer): void {
    this.changed();
    this.targetComputer.set(target);
  }

  protected choosePolicy(policy: WorkflowPolicy | undefined): void {
    this.changed();
    this.policy.set(policy);
  }

  protected chooseAgent(value: string): void {
    this.changed();
    this.requiredAgent.set(value === 'codex' ? 'codex' : undefined);
  }

  protected chooseModelTier(value: string): void {
    this.changed();
    this.modelTier.set(isModelTier(value) ? value : undefined);
  }

  protected readonly importedCommands = computed(() =>
    this.imported
      ? workflowCheckCommands({ title: this.title(), cards: this.cards() })
      : [],
  );

  protected addCheck(card: WorkflowCard): void {
    const checks = [...(card.checks ?? [])];
    if (checks.length >= 5) return;
    checks.push({ name: '', command: '', timeoutSeconds: 300 });
    this.edit({ checks });
  }

  protected editCheck(card: WorkflowCard, index: number, patch: Partial<JobCheck>): void {
    const checks = (card.checks ?? []).map((item, i) => (i === index ? { ...item, ...patch } : item));
    this.edit({ checks });
  }

  protected removeCheck(card: WorkflowCard, index: number): void {
    const checks = (card.checks ?? []).filter((_, i) => i !== index);
    this.edit({ checks: checks.length ? checks : undefined });
  }

  protected chooseCardTier(value: string): void {
    this.edit({ modelTier: isModelTier(value) ? value : undefined });
  }

  protected async checkReadiness() {
    if (this.checking()) return;
    if (this.placement() === 'named' && !this.targetComputer()) {
      this.previewError.set('Choose an external computer.');
      return;
    }
    this.checking.set(true);
    const revision = ++this.previewRevision;
    this.previewError.set('');
    this.preview.set(null);
    try {
      const cards = this.runCards().map((c) => ({
        ...c,
        title:
          c.title.trim() ||
          (c.kind === 'workflow'
            ? c.workflow?.title || 'Workflow ' + c.id
            : (c.kind === 'pause' ? 'Pause ' : 'Job ') + c.id),
        repository: c.repository?.url.trim() ? c.repository : undefined,
      }));
      const data = await firstValueFrom(
        this.http.post<NonNullable<ReturnType<typeof this.preview>>>(
          '/api/diagnostics/preview' +
            (this.templateId ? '?workflow=' + encodeURIComponent(this.templateId) : ''),
          {
            cards,
            title: this.title() || 'Draft',
            targetComputer: this.placement() === 'named' ? this.targetComputer() : undefined,
            localOnly: this.placement() === 'local' || undefined,
            externalOnly: (this.placement() !== 'local' && this.externalOnly()) || undefined,
            requiredAgent: this.requiredAgent(),
            ...(this.modelTier() ? { modelTier: this.modelTier() } : {}),
          },
        ),
      );
      if (revision === this.previewRevision)
        this.preview.set({
          ...data,
          cards: data.cards.map((c) => ({
            ...c,
            matrix: c.matrix.map((m) => ({ ...m, missing: m.missing.map(capabilityName) })),
          })),
        });
    } catch (e) {
      if (revision === this.previewRevision)
        this.previewError.set(
          (e instanceof HttpErrorResponse && e.error?.title) ||
            'Could not check readiness. Try again.',
        );
    } finally {
      this.checking.set(false);
    }
  }

  private changed(): void {
    this.previewRevision++;
    this.preview.set(null);
    this.previewError.set('');
    this.pending.clear();
    this.problem.set(undefined);
    this.files.error.set('');
  }

  protected editParameters(parameters: WorkflowParameter[]): void {
    this.changed();
    this.parameters.set(parameters);
  }

  protected openWizard(event: Event, action: 'configure' | 'run'): void {
    // Some browsers leave the last text input focused on a button click. The dialog
    // remembers the active control when it opens and restores it on dismissal.
    if (event.currentTarget instanceof HTMLElement)
      event.currentTarget.focus({ preventScroll: true });
    if (action === 'configure') this.configuring.set(true);
    else void this.submit('run', undefined, 'wizard');
  }

  protected applyWizard(changes: WizardChanges): void {
    const update = (parameter: WorkflowParameter) => ({
      ...parameter,
      wizard: changes.get(parameter),
    });
    this.editParameters(this.parameters().map(update));
    this.cards.update((cards) =>
      cards.map((card) =>
        card.parameters ? { ...card, parameters: card.parameters.map(update) } : card,
      ),
    );
    this.configuring.set(false);
  }

  protected rename(change: ParameterRename, cardId?: number): void {
    for (const card of this.cards()) {
      if (cardId !== undefined && card.id !== cardId) continue;
      if (card.kind === 'workflow') {
        const workflowValues = renameWorkflowBindings(card, change, cardId);
        if (workflowValues !== card.workflowValues) this.edit({ workflowValues }, card.id);
        continue;
      }
      const prompt = renameReferences(card, change, cardId);
      if (prompt !== card.prompt) this.edit({ prompt }, card.id);
    }
  }

  protected nestedKey(name: string, cardId?: number): string {
    return (cardId ?? '') + ':' + name;
  }

  protected nestedValue(card: WorkflowCard, name: string, cardId?: number): string {
    return card.workflowValues?.find((v) => v.name === name && v.cardId === cardId)?.value ?? '';
  }

  protected focusNested(name: string, cardId?: number): void {
    this.focusedNestedKey = { name, cardId };
  }

  protected editNestedValue(name: string, cardId: number | undefined, value: string): void {
    const current = this.card();
    if (!current || current.kind !== 'workflow') return;
    const existing = (current.workflowValues ?? []).filter(
      (v) => !(v.name === name && v.cardId === cardId),
    );
    const next = value
      ? [...existing, { name, value, ...(cardId !== undefined && { cardId }) }]
      : existing;
    this.edit({ workflowValues: next.length ? next : undefined });
  }

  protected insert(name: string): void {
    if (this.busy() || this.run()) return;
    const current = this.card();
    if (current?.kind === 'workflow') {
      const specs = this.nestedSpecs();
      if (!specs.length) return;
      const target =
        specs.find(
          (s) =>
            s.name === this.focusedNestedKey?.name && s.cardId === this.focusedNestedKey?.cardId,
        ) ?? specs[0];
      const existing = this.nestedValue(current, target.name, target.cardId);
      const next = existing + '{{' + name + '}}';
      if (next.length > 65536) {
        this.invalid(
          'Keep the value within 65,536 characters.',
          'nested',
          current.id,
          undefined,
          this.nestedKey(target.name, target.cardId),
        );
        return;
      }
      this.editNestedValue(target.name, target.cardId, next);
      return;
    }
    const input = this.host.nativeElement.querySelector('textarea');
    if (!input) return;
    const token = '{{' + name + '}}';
    const prompt =
      input.value.slice(0, input.selectionStart) + token + input.value.slice(input.selectionEnd);
    if (prompt.length > input.maxLength) {
      this.invalid('Keep the prompt within 65,536 characters.', 'prompt');
      return;
    }
    const cursor = input.selectionStart + token.length;
    this.edit({ prompt });
    afterNextRender(
      () => {
        input.focus();
        input.setSelectionRange(cursor, cursor);
      },
      { injector: this.injector },
    );
  }

  protected editTitle(title: string): void {
    this.changed();
    this.title.set(title);
  }

  protected edit(patch: Partial<WorkflowCard>, id = this.selected()): void {
    this.changed();
    if (patch.prompt !== undefined && !this.manualTitle()) patch = { ...patch, title: '' };
    this.cards.update((cards) => cards.map((c) => (c.id === id ? { ...c, ...patch } : c)));
  }

  protected setScope(scope: string): void {
    const loop = this.card()?.loop;
    if (loop && (scope === 'prompt' || scope === 'branch' || scope === 'workflow'))
      this.edit({ loop: { ...loop, scope } });
  }

  protected setIntervalText(interval: string): void {
    const card = this.loop();
    if (!card?.loop || this.busy() || this.run()) return;
    const version = ++this.intervalVersion;
    clearTimeout(this.intervalTimer);
    this.edit({ loop: { ...card.loop, interval, seconds: 0 } }, card.id);
    this.intervalState.set(interval.trim() ? 'checking' : 'idle');
    if (!interval.trim()) return;
    this.intervalTimer = setTimeout(async () => {
      const result = await resolveInterval(interval, this.metadata);
      if (this.destroy.destroyed || version !== this.intervalVersion) return;
      this.intervalState.set(result ? 'idle' : 'error');
      if (result) {
        this.intervalSource.set(result.source);
        this.cards.update((cards) =>
          cards.map((c) =>
            c.id === card.id && c.loop ? { ...c, loop: { ...c.loop, seconds: result.seconds } } : c,
          ),
        );
        if (this.problem()?.field === 'interval') this.problem.set(undefined);
      }
    }, 350);
  }

  protected async setupModel(): Promise<void> {
    await this.metadata.setup();
    const loop = this.loop()?.loop;
    if (!this.destroy.destroyed && loop?.interval && this.intervalSource() !== 'Saved interval')
      this.setIntervalText(loop.interval);
  }

  protected repository(url: string, ref: string): void {
    this.edit({ repository: { url, ref } });
  }

  protected select(id: number): void {
    if (this.selected() !== id) this.problem.set(undefined);
    this.selected.set(id);
  }

  protected showEmailSettings(id: number): void {
    this.select(id);
    this.canvas()?.reveal(id);
    afterNextRender(() => this.emailSettings()?.reveal(), { injector: this.injector });
  }

  protected openPicker(
    mode: 'add' | 'replace',
    position?: { x: number; y: number },
    cardId = this.selected(),
  ): void {
    if (this.busy() || this.run()) return;
    if (mode === 'add' && this.cards().length >= MAX_CARDS) return;
    this.picking.set(mode === 'add' ? { mode: 'add', position } : { mode: 'replace', cardId });
  }

  protected pickWorkflow({ definition, templateId }: PickedWorkflow): void {
    const state = this.picking();
    if (!state) return;
    const cards = this.cards();
    if (state.mode === 'replace') {
      const nextCards = cards.map((c) =>
        c.id === state.cardId
          ? {
              ...c,
              title: definition.title,
              workflow: definition,
              templateId,
              workflowValues: undefined,
            }
          : c,
      );
      if (totalNestedCards(nextCards) > MAX_TOTAL_CARDS) {
        this.picking.set(false);
        this.invalid(`Keep nested workflows within ${MAX_TOTAL_CARDS} total steps.`);
        return;
      }
      this.changed();
      this.cards.set(nextCards);
      this.picking.set(false);
      return;
    }

    const id = Math.max(0, ...cards.map((c) => c.id)) + 1;
    const from = this.canvas()?.from();
    const parent = cards.find((c) => c.id === from);
    const last = parent ?? cards.at(-1);
    const next: WorkflowCard = {
      id,
      x: 40,
      y: 60,
      title: definition.title,
      prompt: '',
      kind: 'workflow',
      after: parent ? [parent.id] : [],
      workflow: definition,
      ...(templateId && { templateId }),
    };
    if (totalNestedCards([...cards, next]) > MAX_TOTAL_CARDS) {
      this.picking.set(false);
      this.invalid(`Keep nested workflows within ${MAX_TOTAL_CARDS} total steps.`);
      return;
    }
    if (last) {
      next.x = last.x + 308;
      next.y = last.y;
      if (next.x > 16000) next.x = 40;
      while (
        next.y < 15900 &&
        cards.some((c) => Math.abs(c.x - next.x) < 240 && Math.abs(c.y - next.y) < 140)
      )
        next.y += 160;
    }
    this.changed();
    this.canvas()?.cancel();
    this.cards.set([...cards, next]);
    this.select(id);
    this.move({ id, x: state.position?.x ?? next.x, y: state.position?.y ?? next.y });
    this.canvas()?.reveal(id);
    this.picking.set(false);
  }

  protected add(
    position?: { x: number; y: number; type: WorkflowCardType },
    type = position?.type ?? 'job',
  ): void {
    if (type === 'workflow') {
      this.openPicker('add', position);
      return;
    }
    if (type === 'loop' && this.loop()) return;
    const cards = this.cards();
    if (cards.length >= MAX_CARDS || this.busy() || this.run()) return;
    this.changed();
    const id = Math.max(0, ...cards.map((c) => c.id)) + 1;
    const from = this.canvas()?.from();
    const parent = cards.find((c) => c.id === from);
    const last = parent ?? cards.at(-1);
    const next = newCard(id);
    if (type === 'pause') next.kind = 'pause';
    if (type === 'loop') {
      next.loop = { interval: '', seconds: 0, scope: 'branch' };
      this.intervalSource.set('');
      this.intervalState.set('idle');
      void this.metadata.check();
    }
    if (last) {
      next.x = last.x + 308;
      next.y = last.y;
      if (next.x > 16000) next.x = 40;
      while (
        next.y < 15900 &&
        cards.some((c) => Math.abs(c.x - next.x) < 240 && Math.abs(c.y - next.y) < 140)
      )
        next.y += 160;
    }
    if (parent) next.after = [parent.id];
    this.canvas()?.cancel();
    this.cards.set([...cards, next]);
    this.select(id);
    this.move({ id, x: position?.x ?? next.x, y: position?.y ?? next.y });
    this.canvas()?.reveal(id);
    // The prompt is behind a maximized graph.
    if (this.graph()?.maximized()) return;
    afterNextRender(
      () => this.host.nativeElement.querySelector('textarea')?.focus({ preventScroll: true }),
      { injector: this.injector },
    );
  }

  protected move({ id, x, y }: { id: number; x: number; y: number }): void {
    const clamp = (n: number) => Math.round(Math.min(16000, Math.max(24, n)));
    this.edit({ x: clamp(x), y: clamp(y) }, id);
  }

  protected arrange(): void {
    this.changed();
    this.cards.update(arrange);
    this.canvas()?.reveal(this.selected());
  }

  protected remove(): void {
    this.changed();
    this.canvas()?.cancel();
    const id = this.selected();
    if (this.skipped().has(id)) this.include(id, true);
    if (this.card()?.loop) {
      clearTimeout(this.intervalTimer);
      this.intervalVersion++;
      this.intervalState.set('idle');
    }
    this.cards.update((cards) =>
      cards
        .filter((c) => c.id !== id)
        .map((c) => withLinkedFiles({ ...c, after: c.after.filter((a) => a !== id) })),
    );
    this.select(this.cards()[0]?.id ?? 0);
    this.canvas()?.reveal(this.selected());
  }

  protected link({ from, to }: { from: number; to: number }, checked = true): void {
    this.canvas()?.cancel();
    const message = checked && checkLink(this.cards(), from, to);
    if (message) {
      this.problem.set({ message });
      return;
    }
    const target = this.cards().find((c) => c.id === to)!;
    this.select(to);
    const after = checked ? [...target.after, from] : target.after.filter((id) => id !== from);
    this.edit({ after, filesFrom: withLinkedFiles({ ...target, after }).filesFrom });
  }

  /** Whether the selected step gets the files of a step it runs after (L2-287). */
  protected passFiles(from: number, passed: boolean): void {
    const files = (this.card()?.filesFrom ?? []).filter((id) => id !== from);
    if (passed) files.push(from);
    this.edit({ filesFrom: files.length ? files : undefined });
  }

  protected readonly excluded = computed(() => {
    const cards = this.cards();
    return new Set(
      this.others()
        .filter((c) => checkLink(cards, c.id, this.selected()))
        .map((c) => c.id),
    );
  });

  private invalid(
    message: string,
    field?: Problem['field'],
    id?: number,
    parameter?: ParameterProblem,
    nestedKey?: string,
  ): false {
    if (id) {
      this.select(id);
      this.canvas()?.reveal(id);
    }
    this.problem.set({ message, field, parameter, nestedKey });
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus(),
      { injector: this.injector },
    );
    return false;
  }

  private valid(cards = this.cards(), forRun = false): boolean {
    if (this.placement() === 'named' && !this.targetComputer()) return this.invalid('Choose an external computer.');
    if (!cards.length) return this.invalid('Add a step first.');
    if (totalNestedCards(cards) > MAX_TOTAL_CARDS)
      return this.invalid(`Keep nested workflows within ${MAX_TOTAL_CARDS} total steps.`);
    if (this.manualTitle() && !this.title().trim())
      return this.invalid('Enter a workflow title.', 'workflow');
    for (const card of cards) {
      if (card.kind === 'workflow') {
        if (!card.workflow)
          return this.invalid(`Choose a workflow for step ${card.id}.`, undefined, card.id);
        if (!card.title.trim())
          return this.invalid(`Enter a title for workflow ${card.id}.`, 'title', card.id);
        if (forRun) {
          for (const spec of nestedParameters(card.workflow)) {
            const bound = this.nestedValue(card, spec.name, spec.cardId).trim();
            if (!bound && !spec.defaultValue?.trim()) {
              return this.invalid(
                `Enter a value for ${spec.name} in Workflow ${card.id}.`,
                'nested',
                card.id,
                undefined,
                this.nestedKey(spec.name, spec.cardId),
              );
            }
          }
        }
        continue;
      }
      if (card.kind === 'pause') {
        if (!card.prompt.trim())
          return this.invalid(`Enter instructions for pause ${card.id}.`, 'prompt', card.id);
        if (card.prompt.length > 65536)
          return this.invalid('Keep the instructions within 65,536 characters.', 'prompt', card.id);
        const wrong = decisionProblem(tidyDecision(card.decision));
        if (wrong) return this.invalid(wrong, 'decision', card.id);
        continue;
      }
      if (this.manualTitle() && !card.title.trim())
        return this.invalid(`Enter a title for job ${card.id}.`, 'title', card.id);
      if (card.prompt.length > 65536)
        return this.invalid('Keep the prompt within 65,536 characters.', 'prompt', card.id);
      if (!card.prompt.trim())
        return this.invalid(`Enter a prompt for job ${card.id}.`, 'prompt', card.id);
      if (card.loop && !card.loop.seconds)
        return this.invalid(
          this.intervalState() === 'checking' ? 'Checking interval…' : intervalError,
          'interval',
          card.id,
        );
      const repo = card.repository?.url.trim();
      if (repo && !/^(https:\/\/|ssh:\/\/|git@)/i.test(repo))
        return this.invalid(
          `Check the repository address for job ${card.id}.`,
          'repository',
          card.id,
        );
    }
    const issue = parameterProblem(parameterGroups(this.parameters(), cards), cards);
    if (issue)
      return this.invalid(
        issue.message,
        issue.index === undefined ? 'prompt' : 'parameter',
        issue.cardId,
        issue,
      );
    return true;
  }

  protected closeParameters(): void {
    this.problem.set(undefined);
    this.prompting.set(false);
  }

  protected download(): void {
    if (this.busy()) return;
    const run = this.run();
    if (run) return this.files.download(run.id);
    this.files.error.set('');
    if (!this.valid()) return;
    this.problem.set(undefined);
    this.canvas()?.cancel();
    this.files.downloadDraft(async () => (await this.prepare(undefined, true)).definition);
  }

  private async prepare(launch?: ParameterLaunch, download = false, cards = this.cards()) {
    // Imported metadata is editable. An export of a reopened graph also keeps its existing
    // labels, even when the current computer normally infers them.
    const preserve = this.imported || (download && !!(this.templateId || this.copyId));
    // Pauses and nested workflows are not single agent jobs.
    const jobs = cards.filter((c) => c.kind !== 'pause' && c.kind !== 'workflow');
    const generate = !preserve || jobs.some((c) => !c.title.trim());
    const prompts = cards.flatMap((c, i) =>
      c.kind === 'pause' || c.kind === 'workflow' ? [] : [launch?.prompts[i] ?? c.prompt],
    );
    const generated =
      generate && prompts.length ? await this.metadata.workflow(prompts) : undefined;
    const labels = new Map(jobs.map((c, i) => [c.id, generated?.jobs[i]]));
    const fallbackTitle =
      cards.find((c) => c.kind === 'workflow')?.title || 'Workflow with a pause';
    const definition: WorkflowDefinition = {
      ...(this.placement() === 'named' && { targetComputer: this.targetComputer()! }),
      ...(this.placement() === 'local' && { localOnly: true }),
      ...(this.placement() !== 'local' && this.externalOnly() && { externalOnly: true }),
      ...(this.requiredAgent() ? { requiredAgent: this.requiredAgent() } : {}),
      ...(this.modelTier() ? { modelTier: this.modelTier() } : {}),
      ...(this.policy() && { unattended: this.policy() }),
      title: preserve ? this.title() : (generated?.title ?? this.title().trim()) || fallbackTitle,
      parameters: this.parameters().length ? this.parameters() : undefined,
      cards: withReachableDecisions(cards).map((card) => {
        if (card.kind === 'pause')
          return {
            ...card,
            decision: tidyDecision(card.decision),
            title: card.title.trim() || 'Pause ' + card.id,
          };
        if (card.kind === 'workflow')
          return {
            ...card,
            prompt: '',
            title: card.title.trim() || card.workflow?.title || 'Workflow ' + card.id,
            workflowValues: card.workflowValues?.length ? card.workflowValues : undefined,
          };
        const repo = card.repository;
        const label = preserve && card.title.trim() ? undefined : labels.get(card.id);
        return {
          ...card,
          title: label?.title ?? (preserve ? card.title : card.title.trim()),
          repository: repo?.url.trim()
            ? { url: repo.url.trim(), ref: repo.ref?.trim() || undefined }
            : undefined,
          pushBranch: !!repo?.url.trim() && !!card.pushBranch,
          ...(repo?.url.trim() && card.reviewOnly ? { reviewOnly: true } : { reviewOnly: undefined }),
          ...(repo?.url.trim() && card.checks?.length
            ? {
                checks: card.checks.map((ck) => ({
                  name: ck.name.trim(),
                  command: ck.command,
                  timeoutSeconds: Number(ck.timeoutSeconds) || 300,
                })),
              }
            : { checks: undefined }),
        };
      }),
    };
    return { definition, source: generated?.source ?? '' };
  }

  /** Checks eligible computers for expired or soon-expiring (< 24 h) agent sign-ins (L2-337 AC2). */
  private expiringSignIns(): string[] {
    const required = this.requiredAgent();
    const soon = Date.now() + 24 * 60 * 60 * 1000;
    const warnings: string[] = [];
    const local = this.nodeInfo.node();
    const localName = local?.name || 'This computer';
    if (!this.externalOnly()) {
      for (const agent of local?.agents ?? []) {
        if (required && agent.name !== required) continue;
        if (agent.reason === 'signed-out') warnings.push(`${agent.name} on ${localName} is signed out.`);
        else if (agent.signInExpiresAt) {
          const at = new Date(agent.signInExpiresAt).getTime();
          if (!Number.isNaN(at) && at <= soon)
            warnings.push(`${agent.name} on ${localName} ${at <= Date.now() ? 'sign-in has ended' : `sign-in ends ${new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(at)}`}.`);
        }
      }
    }
    if (!this.localOnly()) {
      for (const peer of this.peersStore.peers()) {
        if (this.targetComputer() && peer.nodeId !== this.targetComputer()?.nodeId) continue;
        if (peer.status !== 'online' || !peer.accepting) continue;
        for (const entry of peerAgentSignIns(peer)) {
          if (required && entry.agent !== required) continue;
          if (entry.signedOut) warnings.push(`${entry.agent} on ${entry.peerName} is signed out.`);
          else if (entry.expiresAt) {
            const at = new Date(entry.expiresAt).getTime();
            if (!Number.isNaN(at) && at <= soon)
              warnings.push(`${entry.agent} on ${entry.peerName} ${at <= Date.now() ? 'sign-in has ended' : `sign-in ends ${new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(at)}`}.`);
          }
        }
      }
    }
    return warnings;
  }

  protected dismissSignInWarning(): void {
    this.signInWarning.set([]);
    this.pendingSignInLaunch = undefined;
  }

  protected startDespiteSignInWarning(): void {
    const saved = this.pendingSignInLaunch;
    this.signInWarning.set([]);
    this.pendingSignInLaunch = undefined;
    void this.submit('run', saved?.launch, saved?.mode ?? 'form', true);
  }

  protected async submit(
    action: Action,
    launch?: ParameterLaunch,
    mode: 'form' | 'wizard' = 'form',
    acknowledgeSignIn = false,
  ): Promise<void> {
    if (this.busy() || this.run()) return;
    const timing = action === 'run' ? this.schedule()?.timing() : undefined;
    if (timing === null) {
      if (this.prompting())
        this.problem.set({ message: 'Go back and choose a future date and time.' });
      return;
    }
    const cards = action === 'run' ? this.runCards() : this.cards();
    if (!this.valid(cards, action === 'run')) return;
    if (action === 'run' && !acknowledgeSignIn) {
      const warnings = this.expiringSignIns();
      if (warnings.length) {
        this.signInWarning.set(warnings);
        this.pendingSignInLaunch = { launch, mode };
        return;
      }
    }
    this.signInWarning.set([]);
    this.problem.set(undefined);
    this.files.error.set('');
    this.canvas()?.cancel();
    if (action === 'run' && !launch && this.groups().length) {
      this.prompting.set(mode);
      return;
    }
    this.operation.set(action);
    try {
      // Retain the ID and resolved fields on transport failure so Retry is safe.
      let submission = this.pending.get(action);
      if (
        !submission ||
        JSON.stringify(submission.body.values) !== JSON.stringify(launch?.values)
      ) {
        const { definition, source } = await this.prepare(launch, false, cards);
        if (this.destroy.destroyed) return;
        const original = action === 'update' ? this.template() : undefined;
        const body = {
          id: original?.id ?? crypto.randomUUID(),
          definition,
          ...(launch && { values: launch.values }),
          ...(action === 'run' && prerequisites(this.selectedWaits())),
          ...(action === 'run' && this.origin && { templateId: this.origin }),
          ...(action !== 'run' && { revision: original?.revision ?? 0 }),
        };
        submission = { body, source };
        this.pending.set(action, submission);
      }
      if (timing) {
        const { definition, values, templateId } = submission.body;
        await firstValueFrom(
          this.http.post(schedulesUrl, { ...timing, definition, values, templateId }),
        );
        if (this.destroy.destroyed) return;
        this.confirmation.show('Workflow scheduled', definition.title);
        await this.router.navigate(['/workflows'], { queryParams: { tab: 'schedules' }, replaceUrl: true });
        return;
      }
      const running = action === 'run';
      const saved = await firstValueFrom(
        this.http.post<WorkflowRun | WorkflowTemplate>(
          running ? url : templatesUrl,
          submission.body,
        ),
      );
      if (this.destroy.destroyed) return;
      this.confirmation.show(
        running ? 'Workflow started' : 'Template saved',
        [saved.definition.title, submission.source].filter(Boolean).join(' · '),
      );
      await this.router.navigate(running ? ['/workflows', saved.id] : ['/workflows'], {
        queryParams: running ? {} : { tab: 'templates' },
        replaceUrl: true,
      });
    } catch (err) {
      if (err instanceof HttpErrorResponse && dependencyError(err)) {
        this.prompting.set(false);
        this.waits.error.set(dependencyError(err));
        return;
      }
      const message = err instanceof HttpErrorResponse ? err.error?.title : undefined;
      this.problem.set({
        message:
          (timing ? scheduleFailure(err) : message) ||
          (action === 'run'
            ? 'Couldn’t start the workflow. Try again.'
            : 'Couldn’t save the template. Try again.'),
      });
    } finally {
      this.operation.set(undefined);
    }
  }
}
