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
