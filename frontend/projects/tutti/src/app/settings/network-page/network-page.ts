import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  AccessItem,
  AccessList,
  AddressField,
  Button,
  CopyButton,
  DescriptionList,
  Fact,
  Icon,
  InlineMessage,
  SettingsLayout,
  SettingsSection,
  Skeleton,
  ToastService,
  type SettingsNavigateEvent,
} from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';
import { HomeNetworkStore, clientAddress } from '../../core/home-network';
import { NodeInfoStore } from '../../core/node-info';
import { SETTINGS_SECTIONS, backToJobs, goToSection } from '../settings-sections';
import { TabletsSection } from '../../pairing/tablets-section/tablets-section';
import { TrustGuide } from './trust-guide/trust-guide';

/**
 * The Network section of the Settings page (L2-076, MP Settings Network) at /settings/network: the Address client
 * programs use, with Copy address and the IP fallback, and Who can connect: the Home network switch, off until the
 * owner turns it on, and the Internet, always refused. Then Tablets (L2-304). The switch shows the wanted state at once, "Turning on…"
 * while it saves, then "Saved. …"; if saving fails it goes back and a toast says so. Then the Certificate (L2-077): the
 * authority's name, file, expiry and fingerprint with Copy fingerprint and Download certificate, and Trust the
 * certificate, the steps for each device and command-line client. Loading and error states.
 */
@Component({
  selector: 'app-network-page',
  imports: [
    SettingsLayout,
    SettingsSection,
    AddressField,
    AccessList,
    AccessItem,
    InlineMessage,
    Button,
    Icon,
    Skeleton,
    DescriptionList,
    Fact,
    CopyButton,
    TabletsSection,
    TrustGuide,
  ],
  templateUrl: './network-page.html',
  styleUrl: './network-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NetworkPage {
  protected readonly store = inject(HomeNetworkStore);
  private readonly router = inject(Router);
  private readonly factory = inject(FactoryStore);
  private readonly node = inject(NodeInfoStore);
  private readonly toasts = inject(ToastService);

  protected readonly sections = SETTINGS_SECTIONS;
  protected readonly factoryName = computed(() => this.factory.factory()?.name ?? this.node.node()?.name ?? null);

  protected readonly address = computed(() => clientAddress(this.store.network()));
  /** "If a device can't find <name>.local, use <address>:7443 instead.": only when there are both. */
  protected readonly fallback = computed(() => {
    const network = this.store.network();
    return network?.hostname && network.address ? { hostname: network.hostname, address: `${network.address}:${network.port}` } : null;
  });

  /** The Certificate part: "<authority> · <name>.local", and the expiry as "19 December 2028". */
  protected readonly certificate = computed(() => {
    const network = this.store.network();
    const ca = network?.certificate;
    if (!ca) return null;
    const validUntil = new Date(ca.validUntil).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' });
    return {
      authority: ca.name,
      name: network.hostname ? `${ca.name} · ${network.hostname}` : ca.name,
      file: ca.file,
      validUntil,
      fingerprint: ca.fingerprint,
    };
  });
  /** The address the commands call: the client address, or the network name with the port while there is no address. */
  protected readonly trustAddress = computed(() => {
    const network = this.store.network();
    return this.address() ?? `https://${network?.hostname ?? 'your-mac.local'}:${network?.port ?? 7443}`;
  });
  /** Where a device downloads the authority over plain HTTP, before it trusts Tutti (L2-077 AC2). */
  protected readonly download = computed(() => {
    const network = this.store.network();
    return `http://${network?.hostname ?? network?.address ?? 'your-mac.local'}/tutti-ca.crt`;
  });

  /** While saving, the switch shows what the owner asked for. */
  private readonly wanted = signal<boolean | null>(null);
  protected readonly saving = signal(false);
  private readonly savedOnce = signal(false);
  protected readonly on = computed(() => this.wanted() ?? this.store.network()?.homeNetwork ?? false);
  protected readonly progress = computed(() => (this.on() ? 'Turning on…' : 'Turning off…'));
  protected readonly saved = computed(() => (this.savedOnce() ? `Saved. Home-network access is ${this.on() ? 'on' : 'off'}.` : ''));
  protected readonly homeText = computed(() =>
    this.on()
      ? `Phones, tablets and computers on ${this.store.network()?.wifi || 'your home network'} can send jobs.`
      : 'Only programs on this computer can send jobs. Other devices are refused.',
  );

  constructor() {
    this.store.load();
  }

  protected turn(on: boolean): void {
    if (this.saving()) return;
    this.wanted.set(on);
    this.saving.set(true);
    this.savedOnce.set(false);
    this.store.setHomeNetwork(on).subscribe({
      next: () => {
        this.wanted.set(null);
        this.saving.set(false);
        this.savedOnce.set(true);
      },
      error: () => {
        this.wanted.set(null);
        this.saving.set(false);
        this.toasts.show({
          tone: 'danger',
          title: `Home-network access wasn't turned ${on ? 'on' : 'off'}`,
          text: "Tutti's local service didn't answer. Try again in a moment.",
        });
      },
    });
  }

  protected go(event: SettingsNavigateEvent): void {
    goToSection(this.router, event);
  }

  protected back(event: MouseEvent): void {
    backToJobs(this.router, event);
  }
}
