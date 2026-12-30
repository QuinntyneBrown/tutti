import { GitHubRepositories, validOwner } from '../../core/github-repositories';
import { LiveAnnouncer } from '@angular/cdk/a11y';
import { CdkDrag, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import {
  AgentCheck,
  Button,
  DescriptionList,
  Dialog,
  DialogFooter,
  DialogText,
  Drawer,
  DrawerFooter,
  DrawerSection,
  Fact,
  FormField,
  Icon,
  InlineMessage,
  InstallApp,
  JoinCode,
  Link,
  NumberField,
  SegmentedControl,
  SettingRow,
  TagInput,
  TextField,
  ToastService,
  type SegmentedValue,
} from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';
import { InstallStore } from '../../core/install-app';
import { JobMetadataGenerator } from '../../core/job-metadata-generator';
import { clockTime, resumeTime } from '../../core/job-view';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore, type AgentStatus } from '../../core/node-info';
import {
  MODEL_TIERS,
  emptyTierValues,
  isModelTier,
  tierValuesFrom,
  type ModelTier,
  type ModelTierMap,
} from '../../core/model-tiers';
import { settingsFieldOf, type NodeSettings, type SettingsField } from '../../core/node-settings';
import { PeersStore, peerAgentSignIns } from '../../core/peers-store';
import { AcceptJobsDialog } from '../accept-jobs-dialog/accept-jobs-dialog';
import { LeaveFactoryDialog } from '../leave-factory-dialog/leave-factory-dialog';

/** One agent's row: the probe result and its editable model, tiers and optional timeout (L2-263, L2-311). */
interface AgentForm {
  name: string;
  model: string;
  tiers: Record<ModelTier, string>;
  savedTiers: Record<ModelTier, string>;
  defaultTiers: Record<ModelTier, string>;
  timeoutEnabled: boolean;
  timeout: string;
  /** Restart after no activity (L2-273): the limits in minutes, and as they were loaded. */
  stallEnabled: boolean;
  stall: number | null;
  toolStall: number | null;
  savedStall: number;
  savedToolStall: number;
}

type AgentField = 'model' | 'timeout' | 'stall' | 'toolStall';

type AgentFieldErrors = Record<string, Partial<Record<AgentField, string>> & { tiers?: Partial<Record<ModelTier, string>> }>;

const MAX_MODEL_LENGTH = 128;
const MODEL_LENGTH_ERROR = 'Must be text of at most 128 characters.';

const DEFAULT_TIMEOUT_SECONDS = '1800';
const MIN_TIMEOUT_SECONDS = 60;
const MAX_TIMEOUT_SECONDS = 14_400;
const DEFAULT_STALL = 15;
const DEFAULT_TOOL_STALL = 60;
const MINUTES_ERROR = 'Enter a whole number from 1 to 1,440.';
const TIMEOUT_ERROR = 'Enter a whole number of seconds from 60 to 14,400.';

const NOT_INSTALLED: Record<string, string> = {
  'not-found': 'Not found',
  'probe-timeout': "Didn't answer",
  'probe-failed': 'Check failed',
  'not-probed': 'Not checked yet',
  'signed-out': 'Signed out',
};

/**
 * This computer's settings (L2-040, MP SettingsDrawer) at /settings over the factory page:
 * name, accepting (with consent, L2-049), slots, labels and agent profiles, saved with
 * PUT /api/node/settings; the factory's name, members, join code, Rotate secret and Leave.
 * Accepting applies at once; everything else waits for Save. A failed save keeps the edits.
 */
@Component({
  selector: 'app-settings-drawer',
  imports: [
    Dialog,
    DialogFooter,
    DialogText,
    Drawer,
    DrawerFooter,
    DrawerSection,
    FormField,
    TextField,
    SettingRow,
    SegmentedControl,
    TagInput,
    AgentCheck,
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    DescriptionList,
    Fact,
    JoinCode,
    Link,
    RouterLink,
    NumberField,
    InlineMessage,
    InstallApp,
    Button,
    Icon,
    AcceptJobsDialog,
    LeaveFactoryDialog,
  ],
  templateUrl: './settings-drawer.html',
  styleUrl: './settings-drawer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsDrawer {
  protected readonly repositories = inject(GitHubRepositories);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);
  private readonly jobs = inject(JobsStore);
  private readonly peers = inject(PeersStore);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  protected readonly node = inject(NodeInfoStore);
  protected readonly store = inject(FactoryStore);
  protected readonly install = inject(InstallStore);

  protected readonly slotOptions = [1, 2, 3, 4, 5, 6, 7, 8];
  protected readonly modelTiers = MODEL_TIERS;

  private readonly metadata = inject(JobMetadataGenerator);
  protected readonly githubOwner = signal(this.repositories.owner());
  protected readonly manualTitle = signal(this.metadata.manualTitle());

  protected readonly name = signal('');
  protected readonly accepting = signal(false);
  protected readonly slots = signal(1);
  protected readonly labels = signal<readonly string[]>([]);
  protected readonly agents = signal<AgentForm[]>([]);

  protected readonly stayAwake = signal(true);
  protected readonly stayAwakeAbove = signal<number | null>(30);
  private power = { stayAwake: true, stayAwakeAbove: 30 };
  /** What holds sleep now, or why nothing does while there is work (L2-280). */
  protected readonly awake = computed(() => {
    const awake = this.node.node()?.awake;
    if (awake?.held) return `Holding sleep now for ${holders(awake)}. The display can still turn off.`;
    if (awake?.reason === 'battery') return `Not holding sleep. The battery is at ${awake.charge} %.`;
    if (awake?.reason === 'unavailable') return 'This computer doesn’t let Tutti hold sleep.';
    return '';
  });

  protected readonly busy = signal(false);
  /** False until GET /api/node/settings answers; Save is held back so defaults never overwrite real settings. */
  protected readonly loaded = signal(false);
  protected readonly errors = signal<Partial<Record<SettingsField | 'githubOwner', string>>>({});
  protected readonly agentErrors = signal<AgentFieldErrors>({});
  /** The failed state: its lead and text, or null. */
  protected readonly failed = signal<{ lead: string; text: string } | null>(null);
  protected readonly consenting = signal(false);
  protected readonly leaving = signal(false);
  protected readonly rotating = signal(false);
  protected readonly joinCode = signal<string | null>(null);
  protected readonly joinCodeFailed = signal(false);

  protected readonly factory = computed(() => this.store.factory());
  protected readonly member = computed(() => this.store.membership() === 'member');
  protected readonly acceptTitle = computed(() => {
    const name = this.factory()?.name;
    return name ? `Accept jobs from ${name}` : 'Accept jobs from other computers';
  });
  /** This computer and every peer it knows, online or not (L2-008). */
  protected readonly members = computed(() => {
    const count = 1 + this.peers.peers().length;
    return count === 1 ? '1 computer' : `${count} computers`;
  });
  protected readonly running = computed(() => {
    const self = this.node.node()?.nodeId;
    return this.jobs.items().filter((j) => j.status === 'Running' && j.node === self).map((j) => j.title);
  });

  protected readonly source = signal({ watcher: 'Checking…', updates: 'Checking…' });
  protected readonly terminal = signal<'idle' | 'opening' | 'failed'>('idle');

  protected openUpdateTerminal(): void {
    if (this.terminal() === 'opening') return;
    this.terminal.set('opening');
    this.http.post('/api/node/update/terminal', null).subscribe({
      next: () => this.terminal.set('idle'),
      error: () => this.terminal.set('failed'),
    });
  }

  constructor() {
    this.http.get<{ watcher: string; updates: string }>('/api/node/update/status').pipe(takeUntilDestroyed()).subscribe({
      next: status => this.source.set(status),
      error: () => this.source.set({ watcher: 'Unavailable', updates: 'Unknown' }),
    });
    this.http.get<NodeSettings>('/api/node/settings').subscribe({
      next: (settings) => {
        this.fill(settings);
        this.loaded.set(true);
      },
      error: () =>
        this.failed.set({
          lead: "Settings didn't load.",
          text: "Tutti on this computer didn't answer. Close the drawer and try again.",
        }),
    });
    // The probe results come from GET /api/node; keep a row for every agent it reports.
    effect(() => {
      const probed = this.node.node()?.agents ?? [];
      untracked(() => this.agents.update((rows) => mergeAgents(rows, probed)));
      if (!untracked(this.name)) untracked(() => this.name.set(this.node.node()?.name ?? ''));
    });
    effect(() => {
      if (this.member()) untracked(() => this.loadJoinCode());
    });
  }

  protected probe(name: string): AgentStatus | undefined {
    return this.node.node()?.agents?.find((a) => a.name === name);
  }

  protected agentStatus(agent: AgentStatus | undefined): string {
    if (!agent) return 'Not checked yet';
    // L2-271
    if (agent.reason === 'usage-limit')
      return `Usage limit${agent.resumesAt ? ` · Resumes about ${resumeTime(agent.resumesAt)}` : ''}`;
    return agent.installed ? 'Installed' : (NOT_INSTALLED[agent.reason ?? ''] ?? 'Not installed');
  }

  protected agentDetail(agent: AgentStatus | undefined): string {
    if (!agent) return '';
    return [
      agent.version,
      agent.path,
      agent.signInExpiresAt ? `Sign-in ends ${this.signInDate(agent.signInExpiresAt)}` : null,
      agent.checkedAt ? `checked ${clockTime(agent.checkedAt)}` : null,
    ]
      .filter(Boolean)
      .join(' · ');
  }

  protected readonly peerSignIns = computed(() =>
    this.peers
      .peers()
      .filter((p) => p.status === 'online')
      .flatMap((p) => peerAgentSignIns(p)),
  );

  protected signInDate(iso: string): string {
    const at = new Date(iso);
    if (Number.isNaN(at.getTime())) return iso;
    return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(at);
  }

  protected setSlots(value: SegmentedValue | null): void {
    if (value !== null) this.slots.set(Number(value));
  }

  private readonly announcer = inject(LiveAnnouncer);

  protected moveAgent(from: number, to: number, source?: EventTarget | null): void {
    const rows = [...this.agents()];
    if (this.busy() || from === to || !rows[from] || !rows[to]) return;
    const button = source instanceof HTMLButtonElement ? source : null;
    const header = button?.closest('.agent-priority');
    moveItemInArray(rows, from, to);
    this.agents.set(rows);
    void this.announcer.announce(`${rows[to].name} moved to position ${to + 1} of ${rows.length}.`);
    if (header && button) {
      afterNextRender(() => {
        const target = button.disabled ? header.querySelector<HTMLButtonElement>('button:enabled') : button;
        target?.focus();
      }, { injector: this.injector });
    }
  }

  protected agentError(name: string, key: AgentField): string {
    return this.agentErrors()[name]?.[key] ?? (key === 'model' || key === 'timeout' ? this.errors()[key] : null) ?? '';
  }

  protected agentTierError(name: string, slug: ModelTier): string {
    return this.agentErrors()[name]?.tiers?.[slug] ?? '';
  }

  protected setAgentTier(name: string, slug: ModelTier, value: string): void {
    this.agents.update((rows) =>
      rows.map((r) => (r.name === name ? { ...r, tiers: { ...r.tiers, [slug]: value } } : r)),
    );
  }

  protected tiersModified(agent: AgentForm): boolean {
    return MODEL_TIERS.some(({ slug }) => agent.tiers[slug].trim() !== agent.defaultTiers[slug].trim());
  }

  protected resetAgentTiers(name: string): void {
    this.agents.update((rows) =>
      rows.map((r) => (r.name === name ? { ...r, tiers: { ...r.defaultTiers } } : r)),
    );
    this.agentErrors.update((current) => {
      if (!current[name]?.tiers) return current;
      const { tiers: _, ...rest } = current[name];
      return { ...current, [name]: rest };
    });
  }

  protected setStall(name: string, change: Partial<Pick<AgentForm, 'stallEnabled' | 'stall' | 'toolStall'>>): void {
    this.agents.update((rows) => rows.map((r) => (r.name === name ? { ...r, ...change } : r)));
    if (change.stallEnabled === false)
      this.agentErrors.update((current) => ({ ...current, [name]: { ...current[name], stall: undefined, toolStall: undefined } }));
  }

  protected setAgent(name: string, key: 'model' | 'timeout', value: string): void {
    this.agents.update((rows) => rows.map((r) => (r.name === name ? { ...r, [key]: value } : r)));
  }

  protected setAgentTimeoutEnabled(name: string, enabled: boolean): void {
    this.agents.update((rows) =>
      rows.map((r) =>
        r.name === name
          ? { ...r, timeoutEnabled: enabled, timeout: enabled && !r.timeout.trim() ? DEFAULT_TIMEOUT_SECONDS : r.timeout }
          : r,
      ),
    );
    if (!enabled) {
      this.agentErrors.update((current) => {
        if (!current[name]?.timeout) return current;
        const { timeout: _, ...rest } = current[name];
        return { ...current, [name]: rest };
      });
    }
  }

  /** The Accept jobs switch: on asks for consent first (L2-049); off applies at once. */
  protected requestAccepting(on: boolean): void {
    if (on) {
      this.consenting.set(true);
      return;
    }
    this.failed.set(null);
    this.http.put<NodeSettings>('/api/node/settings', { accepting: false }).subscribe({
      next: () => this.accepting.set(false),
      error: (error: HttpErrorResponse) =>
        this.failed.set({ lead: 'Accepting is still on.', text: NO_ANSWER }),
    });
  }

  protected close(): void {
    if (!this.busy()) void this.router.navigate(['/jobs']);
  }

  protected save(event?: Event): void {
    event?.preventDefault();
    if (this.busy() || !this.loaded()) return;
    const name = this.name().trim();
    const errors: Partial<Record<SettingsField | 'githubOwner', string>> = {};
    const agentErrors: AgentFieldErrors = {};
    const owner = this.githubOwner().trim();
    if (!validOwner(owner)) errors.githubOwner = 'Enter a valid GitHub username.';
    if (!name || name.length > 64) errors.name = 'Use 1 to 64 characters.';
    const above = this.stayAwakeAbove();
    if (this.stayAwake() && (above === null || !Number.isInteger(above) || above < 5 || above > 100)) {
      errors.stayAwakeAbove = 'Enter a whole number from 5 to 100.';
    }
    const agents = this.agents().map((a) => {
      const minutes = (value: number | null, field: 'stall' | 'toolStall') => {
        if (value !== null && Number.isInteger(value) && value >= 1 && value <= 1440) return value;
        agentErrors[a.name] = { ...agentErrors[a.name], [field]: MINUTES_ERROR };
        return 0;
      };
      const stall = a.stallEnabled ? minutes(a.stall, 'stall') : 0;
      const toolStall = a.stallEnabled ? minutes(a.toolStall, 'toolStall') : a.savedToolStall;
      const limits = {
        ...(stall === a.savedStall ? {} : { stallMinutes: stall }),
        ...(toolStall === a.savedToolStall ? {} : { toolStallMinutes: toolStall }),
      };
      let tiersChanged = false;
      const tierPayload: Partial<ModelTierMap> = {};
      for (const { slug } of MODEL_TIERS) {
        const trimmed = a.tiers[slug].trim();
        if (trimmed.length > MAX_MODEL_LENGTH) {
          agentErrors[a.name] = {
            ...agentErrors[a.name],
            tiers: { ...agentErrors[a.name]?.tiers, [slug]: MODEL_LENGTH_ERROR },
          };
        }
        if (trimmed !== a.savedTiers[slug].trim()) tiersChanged = true;
        tierPayload[slug] = trimmed || null;
      }
      const tiers = tiersChanged ? { tiers: tierPayload } : {};
      if (!a.timeoutEnabled) {
        return { name: a.name, defaultModel: a.model.trim() || null, timeoutSeconds: null, ...limits, ...tiers };
      }
      const raw = a.timeout.trim();
      const parsed = /^\d+$/.test(raw) ? Number(raw) : NaN;
      if (!Number.isInteger(parsed) || parsed < MIN_TIMEOUT_SECONDS || parsed > MAX_TIMEOUT_SECONDS) {
        agentErrors[a.name] = { ...agentErrors[a.name], timeout: TIMEOUT_ERROR };
      }
      return {
        name: a.name,
        defaultModel: a.model.trim() || null,
        timeoutSeconds: Number.isNaN(parsed) ? null : parsed,
        ...limits,
        ...tiers,
      };
    });
    this.failed.set(null);
    this.errors.set(errors);
    this.agentErrors.set(agentErrors);
    if (Object.keys(errors).length || Object.keys(agentErrors).length) {
      this.focusFirstError();
      return;
    }
    this.busy.set(true);
    const body = {
      name,
      slots: this.slots(),
      labels: [...this.labels()],
      agents,
      agentPriority: agents.map((a) => a.name),
      ...(this.stayAwake() === this.power.stayAwake ? {} : { stayAwake: this.stayAwake() }),
      ...(!this.stayAwake() || above === this.power.stayAwakeAbove ? {} : { stayAwakeAbove: above }),
    };
    this.http.put<NodeSettings>('/api/node/settings', body).subscribe({
      next: () => {
        this.busy.set(false);
        this.repositories.save(owner);
        if (this.manualTitle() !== this.metadata.manualTitle()) this.metadata.setManual('title', this.manualTitle());
        this.toasts.show({ tone: 'success', title: 'Settings saved' });
        this.node.load();
        void this.router.navigate(['/jobs']);
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        const parsed = error.status === 400 ? serverErrors(error.error?.errors, agents.map((a) => a.name)) : { fields: {}, agents: {} };
        if (Object.keys(parsed.fields).length || Object.keys(parsed.agents).length) {
          this.errors.set(parsed.fields);
          this.agentErrors.set(parsed.agents);
          this.focusFirstError();
        } else {
          this.failed.set({
            lead: "Settings weren't saved.",
            text: "This computer couldn't write them. Your changes are still here; try again.",
          });
        }
      },
    });
  }

  protected rotate(): void {
    if (this.rotating()) return;
    this.rotating.set(true);
    this.http.post<{ factoryId?: string; name?: string } | null>('/api/factory/rotate-secret', null).subscribe({
      next: (rotated) => {
        this.rotating.set(false);
        // This computer rotated it: record the new ID so the "secret was rotated" banner stays for others' rotations.
        if (rotated?.factoryId && rotated.name) this.store.joined({ factoryId: rotated.factoryId, name: rotated.name, status: 'member' });
        this.toasts.show({
          tone: 'success',
          title: 'Secret rotated',
          text: 'Computers that join from now on need the new join code.',
        });
        this.loadJoinCode();
      },
      error: (error: HttpErrorResponse) => {
        this.rotating.set(false);
        this.toasts.show({
          tone: 'danger',
          title: "The secret wasn't rotated",
          text:
            error.status === 409
              ? 'The factory secret has changed. Enter a new join code before rotating.'
              : NO_ANSWER,
        });
      },
    });
  }

  protected readonly time = clockTime;
  protected readonly jobCount = (n: number): string => (n === 1 ? '1 job' : `${n} jobs`);
  protected readonly updating = signal(false);

  protected readonly historyOpen = signal(false);
  protected readonly historyState = signal<'idle' | 'busy' | 'failed' | 'success'>('idle');

  protected clearHistory(): void {
    if (!this.historyOpen() || this.historyState() === 'busy') return;
    this.historyState.set('busy');
    this.http.delete('/api/node/job-history').subscribe({
      next: () => {
        this.historyOpen.set(false);
        this.historyState.set('success');
        this.jobs.load();
      },
      error: () => this.historyState.set('failed'),
    });
  }

  /** Stops the wait for running jobs; they start again after the update (L2-279). */
  protected updateNow(): void {
    this.updating.set(true);
    this.http.post('/api/node/update/now', null).subscribe({
      error: () => {
        this.updating.set(false);
        this.toasts.show({ tone: 'danger', title: "The update didn't start", text: NO_ANSWER });
      },
    });
  }

  protected copied(): void {
    this.toasts.show({ tone: 'success', title: 'Join code copied' });
  }

  private loadJoinCode(): void {
    this.http.get<{ joinCode: string }>('/api/factory/join-code').subscribe({
      next: ({ joinCode }) => {
        this.joinCode.set(joinCode);
        this.joinCodeFailed.set(false);
      },
      error: () => this.joinCodeFailed.set(true),
    });
  }

  private fill(settings: NodeSettings): void {
    this.name.set(settings.name || this.node.node()?.name || '');
    this.accepting.set(settings.accepting);
    this.slots.set(settings.slots);
    this.labels.set([...settings.labels]);
    this.power = { stayAwake: settings.stayAwake ?? true, stayAwakeAbove: settings.stayAwakeAbove ?? 30 };
    this.stayAwake.set(this.power.stayAwake);
    this.stayAwakeAbove.set(this.power.stayAwakeAbove);
    this.agents.update((rows) =>
      mergeAgents(
        settings.agents.map((a) => {
          const tiers = tierValuesFrom(a.tiers);
          const defaultTiers = tierValuesFrom(a.defaultTiers);
          return {
            name: a.name,
            model: a.defaultModel ?? '',
            tiers,
            savedTiers: { ...tiers },
            defaultTiers,
            timeoutEnabled: a.timeoutSeconds != null,
            timeout: a.timeoutSeconds == null ? '' : String(a.timeoutSeconds),
            ...stallForm(a.stallMinutes, a.toolStallMinutes),
          };
        }),
        this.node.node()?.agents ?? [],
        rows,
      ),
    );
  }

  private focusFirstError(): void {
    afterNextRender(
      () => this.host.nativeElement.querySelector<HTMLElement>('[role="dialog"] [aria-invalid="true"]')?.focus(),
      { injector: this.injector },
    );
  }
}

/** "1 running job", "2 workflows" or both. */
function holders({ jobs, workflows }: { jobs: number; workflows: number }): string {
  const parts = [];
  if (jobs) parts.push(jobs === 1 ? '1 running job' : `${jobs} running jobs`);
  if (workflows) parts.push(workflows === 1 ? '1 workflow' : `${workflows} workflows`);
  return parts.join(' and ');
}

function stallForm(stall = DEFAULT_STALL, toolStall = DEFAULT_TOOL_STALL) {
  return { stallEnabled: stall > 0, stall: stall || DEFAULT_STALL, toolStall, savedStall: stall, savedToolStall: toolStall };
}

/** Agent rows for every configured and every probed agent, keeping edits already made. */
function mergeAgents(rows: AgentForm[], probed: readonly AgentStatus[], previous: AgentForm[] = []): AgentForm[] {
  const out = [...rows];
  for (const p of [
    ...previous,
    ...probed.map((a) => ({
      name: a.name,
      model: '',
      tiers: emptyTierValues(),
      savedTiers: emptyTierValues(),
      defaultTiers: emptyTierValues(),
      timeoutEnabled: false,
      timeout: '',
      ...stallForm(),
    })),
  ]) {
    if (!out.some((r) => r.name === p.name)) out.push(p);
  }
  return out;
}

const AGENT_FIELDS: Record<string, AgentField> = {
  defaultmodel: 'model',
  timeoutseconds: 'timeout',
  stallminutes: 'stall',
  toolstallminutes: 'toolStall',
};

const NO_ANSWER = "Tutti on this computer didn't answer. Try again.";

function serverErrors(
  raw: unknown,
  agentNames: readonly string[],
): { fields: Partial<Record<SettingsField, string>>; agents: AgentFieldErrors } {
  const fields: Partial<Record<SettingsField, string>> = {};
  const agents: AgentFieldErrors = {};
  if (raw && typeof raw === 'object') {
    for (const [key, messages] of Object.entries(raw as Record<string, string[]>)) {
      const text = Array.isArray(messages) ? messages.join(' ') : String(messages);
      const tierIndexed = /^agents\[(\d+)\]\.tiers\.([a-z-]+)$/i.exec(key);
      if (tierIndexed) {
        const name = agentNames[Number(tierIndexed[1])];
        const slug = tierIndexed[2].toLowerCase();
        if (name && isModelTier(slug) && !agents[name]?.tiers?.[slug]) {
          agents[name] = { ...agents[name], tiers: { ...agents[name]?.tiers, [slug]: text } };
          continue;
        }
      }
      const indexed = /^agents\[(\d+)\]\.(defaultmodel|timeoutseconds|stallminutes|toolstallminutes)$/i.exec(key);
      if (indexed) {
        const name = agentNames[Number(indexed[1])];
        const field = AGENT_FIELDS[indexed[2].toLowerCase()];
        if (name && !agents[name]?.[field]) {
          agents[name] = { ...agents[name], [field]: text };
          continue;
        }
      }
      const field = settingsFieldOf(key);
      if (field && !fields[field]) fields[field] = text;
    }
  }
  return { fields, agents };
}
