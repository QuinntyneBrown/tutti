import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  ComputersTable,
  NetworkRing,
  Panel,
  Skeleton,
  type ComputerRow,
  type RingAlone,
  type RingComputer,
} from '@tutti/components';
import { Clock } from '../../core/clock';
import { FactoryStore } from '../../core/factory-store';
import { peerComputerOf, selfComputerOf } from '../../core/job-view';
import { PeersStore } from '../../core/peers-store';
import { MeshStore } from '../../core/mesh-store';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';

/**
 * The Computers panel (L2-039, MP NetworkRing and ComputerRow): the network ring over the
 * computers table, sharing the selected computer.
 * This computer comes first, then every peer from GET /api/peers (issue 051), updated live on
 * the `peers` scope. With no peers the ring is in the MP "alone" (searching) state.
 * CPU and latency are not reported by peers yet: their cells read as a dash.
 */
@Component({
  selector: 'app-computers-panel',
  imports: [Panel, NetworkRing, ComputersTable, Skeleton],
  templateUrl: './computers-panel.html',
  styleUrl: './computers-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ComputersPanel {
  protected readonly node = inject(NodeInfoStore);
  private readonly jobs = inject(JobsStore);
  private readonly router = inject(Router);
  private readonly peers = inject(PeersStore);
  private readonly now = inject(Clock).now;
  private readonly membership = inject(FactoryStore);
  private readonly mesh = inject(MeshStore);

  protected readonly selected = signal<string | null>(null);
  /** The factory's name for the ring and the table caption; this computer's name when it isn't known. */
  protected readonly factory = computed(() => this.membership.factory()?.name ?? this.node.node()?.name ?? '');
  protected readonly computers = computed<ComputerRow[]>(() => {
    const node = this.node.node();
    if (!node) return [];
    const jobs = this.jobs.items();
    const now = this.now();
    return [selfComputerOf(node, jobs), ...this.peers.peers().map((p) => peerComputerOf(p, jobs, now))];
  });
  protected readonly alone = computed<RingAlone>(() =>
    this.mesh.isolated() ? 'isolated' : this.peers.peers().length === 0 ? 'searching' : 'no',
  );
  protected readonly ring = computed<RingComputer[]>(() =>
    this.computers().map(({ name, state, self, busy, slots, status }) => ({
      name,
      state,
      self,
      busy,
      slots,
      lastSeen: state === 'offline' ? status.replace('Offline · last seen ', '') : undefined,
    })),
  );
  protected readonly running = computed(() => this.jobs.items().filter((j) => j.status === 'Running').length);
  protected readonly meta = computed(() => {
    if (this.node.state() === 'loading' || !this.node.node()) return 'Loading…';
    const all = this.computers();
    const online = all.filter((c) => c.state !== 'offline' && c.state !== 'incompatible').length;
    return `${online} of ${all.length} online · ${this.running()} running`;
  });

  protected openJob(id: string): void {
    void this.router.navigate(['/jobs', id]);
  }
}
