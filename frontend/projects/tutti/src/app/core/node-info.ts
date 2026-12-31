import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { filter } from 'rxjs';
import { RealtimeEvents } from './realtime-events';

/** One agent profile's probe result (L2-028). `reason`: not-found, probe-timeout, probe-failed, not-probed, signed-out, usage-limit. */
export interface AgentStatus {
  name: string;
  installed: boolean;
  /** L2-352. Older workers only report scheduling eligibility. */
  executableFound?: boolean;
  readiness?: string;
  setupProvider?: 'claude' | 'codex' | 'agy' | 'copilot' | null;
  path?: string | null;
  version?: string | null;
  reason?: string | null;
  checkedAt?: string | null;
  /** Its runs report activity, so a hung one can be stopped (L2-273). */
  reportsActivity?: boolean;
  /** When a suspended profile takes jobs again (L2-271). */
  resumesAt?: string | null;
  /** When the agent's sign-in ends, only when reported by the agent itself (L2-337). */
  signInExpiresAt?: string | null;
}

export interface NodeInfo {
  nodeId: string;
  name: string;
  agents?: AgentStatus[];
  /** What this computer advertises (L2-022): os:*, agent:*, tool:*, label:*. */
  capabilities?: string[];
  /** Jobs it runs at once, from its settings (L2-039 AC5). */
  slots?: number;
  /** Whether its owner lets it take jobs (L2-049); false shows it paused. */
  accepting?: boolean;
  /** Current CPU utilization percentage (0–100), or null when unavailable (L2-039 AC6). */
  cpu?: number | null;
  /** Whether idle sleep is held now, and for what (L2-280); `reason` says why not while there is work. */
  awake?: { held: boolean; jobs: number; workflows: number; reason?: string | null; charge?: number | null };
  /** An update that waits for these jobs, or is tried again at `retryAt` (L2-279). */
  update?: { version: string; jobs: { jobId: string; title: string }[]; retryAt?: string | null } | null;
  /** The installed build, from the repository's VERSION file (L2-058). */
  version?: string;
}

export type LoadState = 'loading' | 'ready' | 'error';

/** Loads this computer's identity (GET /api/node) for the page frame; reloads on the `node` scope. */
@Injectable({ providedIn: 'root' })
export class NodeInfoStore {
  private readonly http = inject(HttpClient);
  readonly state = signal<LoadState>('loading');
  readonly node = signal<NodeInfo | null>(null);
  /** A "Check again" probe is running (L2-040 AC4). */
  readonly probing = signal(false);
  readonly probeFailed = signal(false);

  constructor() {
    const sub = inject(RealtimeEvents)
      .changes.pipe(filter((scopes) => scopes.has('node')))
      .subscribe(() => this.load());
    inject(DestroyRef).onDestroy(() => sub.unsubscribe());
  }

  load(): void {
    this.state.set('loading');
    this.http.get<NodeInfo>('/api/node').subscribe({
      next: (node) => {
        this.node.set(node);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }

  /** Re-runs the agent probe (POST /api/node/agents/probe) and keeps the results. */
  probeAgents(): void {
    if (this.probing()) return;
    this.probeFailed.set(false);
    this.probing.set(true);
    this.http.post<AgentStatus[]>('/api/node/agents/probe', null).subscribe({
      next: (agents) => {
        this.node.update((node) => (node ? { ...node, agents } : node));
        this.probing.set(false);
      },
      error: () => {
        this.probeFailed.set(true);
        this.probing.set(false);
      },
    });
  }
}
