import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, model, output, signal, untracked, viewChild } from '@angular/core';
import {
  Button,
  DescriptionList,
  Drawer,
  DrawerEyebrow,
  DrawerFooter,
  EntryList,
  Fact,
  FormField,
  InlineMessage,
  TextField,
  TokenStatus,
} from '@tutti/components';
import { Clock } from '../../core/clock';
import {
  ClientTokensStore,
  MAX_ORIGINS,
  ORIGIN_RULE,
  SAVE_FAILED,
  lastUsedText,
  normalizeOrigin,
  shortDate,
  tokenState,
  type ClientTokenInfo,
} from '../../core/client-tokens';
import { jobTemplatesUrl } from '../../jobs/job-template';
import { WorkflowChoice } from '../workflow-choice/workflow-choice';

/**
 * A client's drawer (L2-061, MP Clients `client`), opened from its row: the token's prefix, when it
 * was created and last used, a **Name** field, its **Allowed web origins** (L2-078) with **Add origin** and a
 * remove button for each, the saved workflows it may start (L2-285), **Save changes**, which saves them all, and
 * **Revoke token**, which asks first in the Revoke dialog. A revoked client shows its revoked date, the note and **Close**.
 * The drawer returns focus to the control that opened it.
 */
@Component({
  selector: 'app-client-drawer',
  imports: [Drawer, DrawerEyebrow, DrawerFooter, Button, DescriptionList, Fact, FormField, TextField, InlineMessage, TokenStatus, EntryList, WorkflowChoice],
  templateUrl: './client-drawer.html',
  styleUrl: './client-drawer.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientDrawer {
  private readonly store = inject(ClientTokensStore);
  private readonly clock = inject(Clock);

  readonly token = input<ClientTokenInfo | null>(null);
  readonly open = model(false);
  /** The owner asked to revoke: the page opens the Revoke dialog over the drawer. */
  readonly revoke = output<void>();
  readonly saved = output<ClientTokenInfo>();

  protected readonly name = signal('');
  protected readonly error = signal('');
  protected readonly origins = signal<readonly string[]>([]);
  protected readonly jobTemplatesUrl = jobTemplatesUrl;
  protected readonly workflows = signal<readonly string[]>([]);
  protected readonly jobTemplates = signal<readonly string[]>([]);
  private readonly workflowChoice = viewChild<WorkflowChoice>('workflowChoice');
  private readonly jobTemplateChoice = viewChild<WorkflowChoice>('jobTemplateChoice');
  private readonly originList = viewChild(EntryList);
  protected readonly originError = signal('');
  protected readonly originHelp = 'Scheme and host, with a port if it has one — e.g. https://kitchen.local:5173';
  protected readonly failure = signal('');
  protected readonly busy = signal(false);

  protected readonly view = computed(() => {
    const t = this.token();
    if (!t) return null;
    return {
      state: tokenState(t),
      prefix: `tutti_${t.prefix}…`,
      created: shortDate(t.createdAt),
      lastUsed: t.lastUsedAt ? lastUsedText(t.lastUsedAt, this.clock.now()) : 'Never',
      revoked: t.revokedAt ? shortDate(t.revokedAt) : null,
    };
  });

  constructor() {
    // Each time it opens, the field starts from the client's current name.
    effect(() => {
      if (this.open()) untracked(() => this.reset());
    });
  }

  private reset(): void {
    this.name.set(this.token()?.name ?? '');
    this.origins.set(this.token()?.allowedOrigins ?? []);
    this.workflows.set(this.token()?.workflows ?? []);
    this.jobTemplates.set(this.token()?.jobTemplates ?? []);
    this.originList()?.clear();
    this.originError.set('');
    this.error.set('');
    this.failure.set('');
    this.busy.set(false);
  }

  /** The chosen workflows and job templates, when the owner changed them; otherwise the node keeps its lists. */
  private chosenWorkflows(): { workflows?: string[]; jobTemplates?: string[] } {
    const out: { workflows?: string[]; jobTemplates?: string[] } = {};
    const now = this.workflowChoice()?.saved() ?? [];
    const was = this.token()?.workflows ?? [];
    if (!(this.workflows().length === was.length && this.workflows().every((id) => was.includes(id)))) out.workflows = now;
    const nowJobs = this.jobTemplateChoice()?.saved() ?? [];
    const wasJobs = this.token()?.jobTemplates ?? [];
    if (!(this.jobTemplates().length === wasJobs.length && this.jobTemplates().every((id) => wasJobs.includes(id)))) out.jobTemplates = nowJobs;
    return out;
  }

  /** Add origin: checked here as the node checks it; nothing is saved until Save changes. */
  protected addOrigin(value: string): void {
    const origin = normalizeOrigin(value);
    if (!origin) {
      this.originError.set(ORIGIN_RULE);
      return;
    }
    if (!this.origins().includes(origin)) {
      if (this.origins().length >= MAX_ORIGINS) {
        this.originError.set(`Use at most ${MAX_ORIGINS} origins.`);
        return;
      }
      this.origins.update((list) => [...list, origin]);
    }
    this.originList()?.clear();
  }

  protected removeOrigin(origin: string): void {
    this.origins.update((list) => list.filter((o) => o !== origin));
  }

  protected save(event?: Event): void {
    event?.preventDefault();
    const token = this.token();
    if (!token || this.busy()) return;
    const name = this.name().trim();
    this.failure.set('');
    if (!name) {
      this.error.set('Give the client a name.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    this.store.update(token.id, { name, allowedOrigins: [...this.origins()], ...this.chosenWorkflows() }).subscribe({
      next: (renamed) => {
        this.busy.set(false);
        this.open.set(false);
        this.saved.emit(renamed);
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(false);
        const errors = (e.error?.errors ?? {}) as Record<string, string[]>;
        const nameError = errors['name']?.[0];
        const originError = Object.entries(errors).find(([key]) => key.startsWith('allowedOrigins'))?.[1]?.[0];
        if (originError && e.status === 400) this.originError.set(originError);
        if (nameError && (e.status === 400 || e.status === 409)) this.error.set(nameError);
        else if (originError && e.status === 400) return;
        else if (e.status === 409 && e.error?.detail) this.failure.set(e.error.detail);
        else this.failure.set(SAVE_FAILED);
      },
    });
  }
}
