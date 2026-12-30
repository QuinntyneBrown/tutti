import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { filter } from 'rxjs';
import { RealtimeEvents } from './realtime-events';

/** A peer's liveness (L2-009) or an incompatible protocol (L2-013). */
export type PeerStatus = 'online' | 'suspect' | 'offline' | 'incompatible';

/** One peer of the current factory, as GET /api/peers lists it (L2-008). */
export interface PeerInfo {
  nodeId: string;
  name: string;
  status: PeerStatus;
  address: string;
  port: number;
  protocolVersion: number;
  capabilities: string[];
  totalSlots: number;
  freeSlots: number;
  accepting: boolean;
  runningJobs: string[];
  lastSeen: string;
  clockSkew: boolean;
  /** Peer CPU utilization percentage (0–100), or null when unavailable (L2-039 AC6). */
  cpu?: number | null;
  /** Peer round-trip latency in whole milliseconds, or null when unavailable (L2-039 AC6). */
  latencyMs?: number | null;
}

export interface PeerAgentSignIn {
  peerName: string;
  agent: string;
  signedOut: boolean;
  expiresAt?: string;
}

export const SIGN_IN_EXPIRY_PREFIX = 'tutti:signin-exp:';
export const SUSPENDED_PREFIX = 'tutti:suspended:';

/** Reads reported sign-in expiry and signed-out state from a peer's announced capabilities (L2-337). */
export function peerAgentSignIns(peer: PeerInfo): PeerAgentSignIn[] {
  const results = new Map<string, PeerAgentSignIn>();
  for (const cap of peer.capabilities ?? []) {
    if (cap.startsWith(SIGN_IN_EXPIRY_PREFIX)) {
      const rest = cap.slice(SIGN_IN_EXPIRY_PREFIX.length);
      const sep = rest.lastIndexOf(':');
      if (sep <= 0) continue;
      const agent = rest.slice(0, sep);
      const seconds = Number(rest.slice(sep + 1));
      if (!Number.isFinite(seconds) || seconds <= 0) continue;
      results.set(agent, {
        peerName: peer.name || peer.nodeId.slice(0, 8),
        agent,
        signedOut: false,
        expiresAt: new Date(seconds * 1000).toISOString(),
      });
    } else if (cap.startsWith(SUSPENDED_PREFIX)) {
      const parts = cap.slice(SUSPENDED_PREFIX.length).split(':');
      if (parts.length >= 2 && parts[1] === 'signed-out') {
        results.set(parts[0], {
          peerName: peer.name || peer.nodeId.slice(0, 8),
          agent: parts[0],
          signedOut: true,
        });
      }
    }
  }
  return [...results.values()];
}

/**
 * The factory's peers (L2-039) from GET /api/peers, reloaded whenever the `peers` scope
 * changes (L2-034): a peer turning suspect or offline is published by the node, so the page
 * follows it without a reload. A failed load keeps the last list.
 */
@Injectable({ providedIn: 'root' })
export class PeersStore {
  private readonly http = inject(HttpClient);
  readonly peers = signal<readonly PeerInfo[]>([]);
  /** Peer names by node id, to name the computers that run jobs. */
  readonly names = computed(() => new Map(this.peers().filter((p) => p.name).map((p) => [p.nodeId, p.name])));

  constructor() {
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => scopes.has('peers')))
      .subscribe(() => this.load());
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  load(): void {
    this.http.get<PeerInfo[]>('/api/peers').subscribe({
      next: (peers) => this.peers.set(peers),
      error: () => undefined,
    });
  }
}
