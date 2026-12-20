import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';

/**
 * What the Network section shows (L2-076), from `GET /api/node/network`: this computer's network name
 * (`<name>.local`), its home network address, the gateway's port for both, the Wi-Fi it is on, and whether the
 * owner has turned home network access on, and Tutti's certificate authority for devices to trust (L2-077). A name,
 * an address, a Wi-Fi or an authority that is not known is left out.
 */
export interface NetworkSettings {
  hostname?: string | null;
  address?: string | null;
  port: number;
  wifi?: string | null;
  homeNetwork: boolean;
  /** Tutti's local certificate authority (L2-077); left out when this computer has none. */
  certificate?: AuthorityCertificate | null;
}

/** The Certificate part: the authority's name, its file, when it expires (ISO 8601) and its SHA-256 fingerprint. */
export interface AuthorityCertificate {
  name: string;
  file: string;
  validUntil: string;
  fingerprint: string;
}

/** The Network section's settings: loaded once per visit, and the owner's switch for home network access. */
@Injectable({ providedIn: 'root' })
export class HomeNetworkStore {
  private readonly http = inject(HttpClient);
  readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  readonly network = signal<NetworkSettings | null>(null);

  load(): void {
    this.state.set('loading');
    this.http.get<NetworkSettings>('/api/node/network').subscribe({
      next: (network) => {
        this.network.set(network);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }

  /** Turns home network access on or off; the gateway follows it for the next connection. */
  setHomeNetwork(on: boolean): Observable<NetworkSettings> {
    return this.http.put<NetworkSettings>('/api/node/network', { homeNetwork: on }).pipe(tap((network) => this.network.set(network)));
  }
}

/** The address client programs use: `https://<name>.local:7443`, or the IP address when the name is not known; null with no network. */
export function clientAddress(network: NetworkSettings | null): string | null {
  if (!network?.address) return null;
  return `https://${network.hostname || network.address}:${network.port}`;
}
