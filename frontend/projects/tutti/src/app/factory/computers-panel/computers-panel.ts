import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  ComputersTable,
  NetworkRing,
  Panel,
  Skeleton,
  type ComputerRow,
  type RingComputer,
} from '@tutti/components';
import { selfComputerOf } from '../../core/job-view';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';

/**
 * The Computers panel (L2-039, MP NetworkRing and ComputerRow): the network ring over the
 * computers table, sharing the selected computer.
 *
 * TODO(issues 032, 051): peers, their slots, CPU, latency and offline times come with presence
 * and the computers strip. Until the node reports peers this panel shows this computer alone,
 * as the MP "alone" state does, and never invents other computers.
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

  protected readonly selected = signal<string | null>(null);
  protected readonly factory = computed(() => this.node.node()?.name ?? '');
  protected readonly computers = computed<ComputerRow[]>(() => {
    const node = this.node.node();
    return node ? [selfComputerOf(node, this.jobs.items())] : [];
  });
  protected readonly ring = computed<RingComputer[]>(() =>
    this.computers().map(({ name, state, self, busy, slots }) => ({ name, state, self, busy, slots })),
  );
  protected readonly running = computed(() => this.jobs.items().filter((j) => j.status === 'Running').length);
  protected readonly meta = computed(() => {
    if (this.node.state() === 'loading' || !this.node.node()) return 'Loading…';
    const online = this.computers().length;
    return `${online} of ${online} online · ${this.running()} running`;
  });

  protected openJob(id: string): void {
    void this.router.navigate(['/jobs', id]);
  }
}
