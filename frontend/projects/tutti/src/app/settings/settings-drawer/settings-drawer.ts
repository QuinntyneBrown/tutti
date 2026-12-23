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
import { Router } from '@angular/router';
import {
  AgentCheck,
  Button,
  DescriptionList,
  Drawer,
  DrawerFooter,
  DrawerSection,
  Fact,
  FormField,
  FormRow,
  Icon,
  InlineMessage,
  JoinCode,
  SegmentedControl,
  SettingRow,
  TagInput,
  TextField,
  ToastService,
  ToggleTags,
  type SegmentedValue,
} from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';
import { JobMetadataGenerator } from '../../core/job-metadata-generator';
import { JOB_KINDS, clockTime } from '../../core/job-view';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore, type AgentStatus } from '../../core/node-info';
import { settingsFieldOf, type NodeSettings, type SettingsField } from '../../core/node-settings';
import { PeersStore } from '../../core/peers-store';
import { AcceptJobsDialog } from '../accept-jobs-dialog/accept-jobs-dialog';
import { LeaveFactoryDialog } from '../leave-factory-dialog/leave-factory-dialog';

/** One agent's row: the probe result and its editable model and timeout. */
interface AgentForm {
  name: string;
  model: string;
  timeout: string;
}

const NOT_INSTALLED: Record<string, string> = {
  'not-found': 'Not found',
  'probe-timeout': "Didn't answer",
  'probe-failed': 'Check failed',
  'not-probed': 'Not checked yet',
};

/**
 * This computer's settings (L2-040, MP SettingsDrawer) at /settings over the factory page:
 * name, accepting (with consent, L2-049), slots, kinds, labels and agent profiles, saved with
 * PUT /api/node/settings; the factory's name, members, join code, Rotate secret and Leave.
 * Accepting applies at once; everything else waits for Save. A failed save keeps the edits.
 */
@Component({
  selector: 'app-settings-drawer',
  imports: [
    Drawer,
    DrawerFooter,
    DrawerSection,
    FormField,
    FormRow,
    TextField,
    SettingRow,
    SegmentedControl,
    ToggleTags,
    TagInput,
    AgentCheck,
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    DescriptionList,
    Fact,
    JoinCode,
    InlineMessage,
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

  protected readonly kindOptions = [...JOB_KINDS];
  protected readonly slotOptions = [1, 2, 3, 4, 5, 6, 7, 8];

  private readonly metadata = inject(JobMetadataGenerator);
  protected readonly githubOwner = signal(this.repositories.owner());
  protected readonly manualTitle = signal(this.metadata.manualTitle());
  protected readonly manualKind = signal(this.metadata.manualKind());

  protected readonly name = signal('');
  protected readonly accepting = signal(false);
  protected readonly slots = signal(1);
  protected readonly kinds = signal<readonly string[]>([...JOB_KINDS]);
  protected readonly labels = signal<readonly string[]>([]);
  protected readonly agents = signal<AgentForm[]>([]);

  protected readonly busy = signal(false);
  /** False until GET /api/node/settings answers; Save is held back so defaults never overwrite real settings. */
  protected readonly loaded = signal(false);
  protected readonly errors = signal<Partial<Record<SettingsField | 'githubOwner', string>>>({});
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

  constructor() {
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
    return agent.installed ? 'Installed' : (NOT_INSTALLED[agent.reason ?? ''] ?? 'Not installed');
  }

  protected agentDetail(agent: AgentStatus | undefined): string {
    if (!agent) return '';
    return [agent.version, agent.path, agent.checkedAt ? `checked ${clockTime(agent.checkedAt)}` : null]
      .filter(Boolean)
      .join(' · ');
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

  protected setAgent(name: string, key: 'model' | 'timeout', value: string): void {
    this.agents.update((rows) => rows.map((r) => (r.name === name ? { ...r, [key]: value } : r)));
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
    const owner = this.githubOwner().trim();
    if (!validOwner(owner)) errors.githubOwner = 'Enter a valid GitHub username.';
    if (!name || name.length > 64) errors.name = 'Use 1 to 64 characters.';
    const agents = this.agents().map((a) => ({
      name: a.name,
      defaultModel: a.model.trim() || null,
      timeoutSeconds: a.timeout.trim() ? Number(a.timeout.trim()) : null,
    }));
    if (agents.some((a) => a.timeoutSeconds !== null && !(Number.isInteger(a.timeoutSeconds) && a.timeoutSeconds > 0))) {
      errors.timeout = 'Enter a whole number of seconds.';
    }
    this.failed.set(null);
    this.errors.set(errors);
    if (Object.keys(errors).length) {
      this.focusFirstError();
      return;
    }
    this.busy.set(true);
    const body = {
      name,
      slots: this.slots(),
      kinds: [...this.kinds()],
      labels: [...this.labels()],
      agents,
      agentPriority: agents.map((a) => a.name),
    };
    this.http.put<NodeSettings>('/api/node/settings', body).subscribe({
      next: () => {
        this.busy.set(false);
        this.repositories.save(owner);
        if (this.manualTitle() !== this.metadata.manualTitle()) this.metadata.setManual('title', this.manualTitle());
        if (this.manualKind() !== this.metadata.manualKind()) this.metadata.setManual('kind', this.manualKind());
        this.toasts.show({ tone: 'success', title: 'Settings saved' });
        this.node.load();
        void this.router.navigate(['/jobs']);
      },
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        const fieldErrors = error.status === 400 ? serverErrors(error.error?.errors) : {};
        if (Object.keys(fieldErrors).length) {
          this.errors.set(fieldErrors);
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
    this.kinds.set(this.kindOptions.filter((k) => settings.kinds.includes(k)));
    this.labels.set([...settings.labels]);
    this.agents.update((rows) =>
      mergeAgents(
        settings.agents.map((a) => ({
          name: a.name,
          model: a.defaultModel ?? '',
          timeout: a.timeoutSeconds == null ? '' : String(a.timeoutSeconds),
        })),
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

/** Agent rows for every configured and every probed agent, keeping edits already made. */
function mergeAgents(rows: AgentForm[], probed: readonly AgentStatus[], previous: AgentForm[] = []): AgentForm[] {
  const out = [...rows];
  for (const p of [...previous, ...probed.map((a) => ({ name: a.name, model: '', timeout: '' }))]) {
    if (!out.some((r) => r.name === p.name)) out.push(p);
  }
  return out;
}

const NO_ANSWER = "Tutti on this computer didn't answer. Try again.";

function serverErrors(raw: unknown): Partial<Record<SettingsField, string>> {
  const out: Partial<Record<SettingsField, string>> = {};
  if (raw && typeof raw === 'object') {
    for (const [key, messages] of Object.entries(raw as Record<string, string[]>)) {
      const field = settingsFieldOf(key);
      if (field && !out[field]) out[field] = Array.isArray(messages) ? messages.join(' ') : String(messages);
    }
  }
  return out;
}
