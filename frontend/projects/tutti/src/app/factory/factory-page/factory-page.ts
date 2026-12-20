import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { Button, ErrorPage, FactoryLayout, Icon } from '@tutti/components';
import { JobDetailStore } from '../../core/job-detail-store';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import { MeshStore } from '../../core/mesh-store';
import { MeshBanners } from '../mesh-banners/mesh-banners';
import { ActivityPanel } from '../activity-panel/activity-panel';
import { ComputersPanel } from '../computers-panel/computers-panel';
import { JobsPanel } from '../jobs-panel/jobs-panel';

/**
 * The factory page (L2-036, MP Factory screen): the library FactoryLayout with the Computers
 * panel on the left and Jobs over Activity on the right. The job detail and settings drawers
 * are child routes drawn over it. When this computer's service does not answer, or the routed
 * job does not exist, the page body becomes a whole-page error and the header stays.
 */
@Component({
  selector: 'app-factory-page',
  imports: [FactoryLayout, ErrorPage, Button, Icon, RouterLink, RouterOutlet, MeshBanners, ComputersPanel, JobsPanel, ActivityPanel],
  templateUrl: './factory-page.html',
  styleUrl: './factory-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FactoryPage {
  protected readonly node = inject(NodeInfoStore);
  protected readonly detail = inject(JobDetailStore);
  private readonly jobs = inject(JobsStore);
  private readonly peers = inject(PeersStore);
  private readonly mesh = inject(MeshStore);

  constructor() {
    this.jobs.load();
    this.peers.load();
    this.mesh.load();
    this.mesh.load();
  }

  protected retry(): void {
    this.node.load();
    this.jobs.load();
    this.peers.load();
  }
}
