import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import {
  Button,
  Icon,
  IconButton,
  SettingsLayout,
  Skeleton,
  Table,
  TokenStatus,
  ToastService,
  type SettingsNavigateEvent,
  type SettingsSectionLink,
} from '@tutti/components';
import { Clock } from '../../core/clock';
import {
  ClientTokensStore,
  lastUsedText,
  originsText,
  shortDate,
  tokenState,
  type ClientTokenInfo,
  type CreatedClientToken,
} from '../../core/client-tokens';
import { FactoryStore } from '../../core/factory-store';
import { NodeInfoStore } from '../../core/node-info';
import { ClientDrawer } from '../client-drawer/client-drawer';
import { ClientTokenDialog } from '../client-token-dialog/client-token-dialog';
import { RevokeClientDialog } from '../revoke-client-dialog/revoke-client-dialog';
import { NewClientDialog } from '../new-client-dialog/new-client-dialog';

/** The Settings page's sections (L2-059). Network joins with issue 115. */
export const SETTINGS_SECTIONS: readonly SettingsSectionLink[] = [
  { id: 'clients', label: 'Clients', hint: 'Tokens for programs that send jobs', icon: 'plug', href: '/settings/clients' },
];

/** One row of the clients table, ready to show. */
interface ClientRow {
  token: ClientTokenInfo;
  state: ReturnType<typeof tokenState>;
  prefix: string;
  origins: string;
  created: string;
  lastUsed: string | null;
  revoked: string | null;
}

/**
 * The Clients section of the Settings page (L2-059, L2-061, MP Clients screen) at /settings/clients:
 * New client, the clients table with its loading, empty and error states, the New client and token
 * dialogs, and each client's drawer with the Revoke dialog. The token dialog holds the only copy of a
 * new token. Revoked clients stay listed.
 */
@Component({
  selector: 'app-clients-page',
  imports: [SettingsLayout, Button, Icon, IconButton, Skeleton, Table, TokenStatus, NewClientDialog, ClientTokenDialog, ClientDrawer, RevokeClientDialog],
  templateUrl: './clients-page.html',
  styleUrl: './clients-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClientsPage {
  protected readonly store = inject(ClientTokensStore);
  private readonly router = inject(Router);
  private readonly factory = inject(FactoryStore);
  private readonly node = inject(NodeInfoStore);
  private readonly clock = inject(Clock);
  private readonly toasts = inject(ToastService);

  protected readonly sections = SETTINGS_SECTIONS;
  protected readonly factoryName = computed(() => this.factory.factory()?.name ?? this.node.node()?.name ?? null);
  protected readonly description = computed(
    () =>
      `Programs that send jobs to ${this.factoryName() ?? 'this factory'} — command-line tools, or web apps on a phone, tablet or computer. Each one uses its own token.`,
  );

  protected readonly rows = computed<ClientRow[]>(() =>
    this.store.tokens().map((token) => ({
      token,
      state: tokenState(token),
      prefix: `tutti_${token.prefix}…`,
      origins: originsText(token.allowedOrigins.length),
      created: shortDate(token.createdAt),
      lastUsed: token.lastUsedAt ? lastUsedText(token.lastUsedAt, this.clock.now()) : null,
      revoked: token.revokedAt ? shortDate(token.revokedAt) : null,
    })),
  );
  protected readonly active = computed(() => this.rows().filter((r) => r.state !== 'revoked').length);
  protected readonly revoked = computed(() => this.rows().length - this.active());

  protected readonly newClientOpen = signal(false);
  protected readonly tokenOpen = signal(false);
  protected readonly created = signal<CreatedClientToken | null>(null);
  private readonly newClient = viewChild(NewClientDialog);
  private readonly tokenDialog = viewChild(ClientTokenDialog);
  private readonly revokeDialog = viewChild(RevokeClientDialog);

  /** The client whose drawer is open, or was last open; read from the list so it stays current. */
  private readonly openId = signal<string | null>(null);
  protected readonly openToken = computed(() => this.store.tokens().find((t) => t.id === this.openId()) ?? null);
  protected readonly drawerOpen = signal(false);
  protected readonly revokeOpen = signal(false);

  constructor() {
    this.store.load();
  }

  protected openNewClient(): void {
    this.newClient()?.reset();
    this.newClientOpen.set(true);
  }

  protected showToken(token: CreatedClientToken): void {
    this.tokenDialog()?.reset();
    this.created.set(token);
    this.tokenOpen.set(true);
  }

  /** Forgets the token once its dialog closes. */
  protected tokenOpenChange(open: boolean): void {
    this.tokenOpen.set(open);
    if (!open) this.created.set(null);
  }

  protected openClient(token: ClientTokenInfo): void {
    this.openId.set(token.id);
    this.drawerOpen.set(true);
  }

  protected askRevoke(): void {
    this.revokeDialog()?.reset();
    this.revokeOpen.set(true);
  }

  protected onSaved(token: ClientTokenInfo): void {
    this.toasts.show({ tone: 'success', title: 'Changes saved', text: token.name });
  }

  protected onRevoked(token: ClientTokenInfo): void {
    this.drawerOpen.set(false);
    this.toasts.show({ tone: 'info', title: 'Token revoked', text: `${token.name} can no longer send jobs.` });
  }

  protected go(event: SettingsNavigateEvent): void {
    if (event.event.metaKey || event.event.ctrlKey || event.event.shiftKey) return;
    event.event.preventDefault();
    void this.router.navigateByUrl(event.section.href);
  }

  protected back(event: MouseEvent): void {
    if (event.metaKey || event.ctrlKey || event.shiftKey) return;
    event.preventDefault();
    void this.router.navigateByUrl('/jobs');
  }
}
