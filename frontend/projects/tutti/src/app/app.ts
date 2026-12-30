import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AppFrame, Icon, SyncPill, ThemeService, ToastRegion, TopBar, type SyncState } from '@tutti/components';
import { JobStatusAnnouncer } from './core/job-status-announcer';
import { JobToasts } from './core/job-toasts';
import { LiveAnnouncer } from './core/live-announcer';
import { NewJobDialogState } from './core/new-job-dialog-state';
import { NodeInfoStore } from './core/node-info';
import { FactoryStore } from './core/factory-store';
import { MeshStore } from './core/mesh-store';
import { PeersStore } from './core/peers-store';
import { RealtimeEvents } from './core/realtime-events';
import { THIS_DEVICE } from './core/this-device';
import { NewJobDialog } from './jobs/new-job-dialog/new-job-dialog';

/**
 * The shell (MP Factory and Welcome screens): the library app frame and top bar, the routed
 * page, the New job dialog, the toast region with the job toasts (issue 027) and the polite
 * live region (L2-056 AC3).
 * The header's sync pill (L2-036 AC8) shows the multicast group from GET /api/health and the
 * online peers, or "isolated" with "No network" when this computer has no usable network.
 * On /welcome the top bar shows the lockup and theme toggle. Standalone pages supply their own header.
 */
@Component({
  selector: 'app-root',
  imports: [AppFrame, Icon, RouterLink, TopBar, SyncPill, ToastRegion, RouterOutlet, NewJobDialog],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly node = inject(NodeInfoStore);
  private readonly factory = inject(FactoryStore);
  protected readonly live = inject(LiveAnnouncer);
  private readonly router = inject(Router);
  protected readonly newJob = inject(NewJobDialogState);
  protected readonly mesh = inject(MeshStore);
  private readonly peers = inject(PeersStore);

  /** A paired tablet has tablet mode only (L2-304), so it never shows the bar with its links. */
  private readonly paired = inject(THIS_DEVICE) === 'paired';

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e): e is NavigationEnd => e instanceof NavigationEnd),
      map((e) => e.urlAfterRedirects),
    ),
    { initialValue: this.router.url },
  );
  protected readonly onWelcome = computed(() => this.url().startsWith('/welcome'));
  /** The Settings page (L2-059), which has its own app bar; /settings alone is the drawer. */
  protected readonly onSettingsPage = computed(() => this.url().startsWith('/settings/'));
  /** A job's own page (L2-038), which also has its own app bar. */
  protected readonly onJobPage = computed(() => /^\/jobs\/[^/?#]+/.test(this.url()));
  /** Pages that draw their own app bar instead of the top bar. */
  protected readonly ownBar = computed(
    () =>
      this.paired ||
      this.onSettingsPage() ||
      this.onJobPage() ||
      this.url().startsWith('/workflows') ||
      this.url().startsWith('/report-cards') ||
      this.url().startsWith('/gantt') ||
      this.url().startsWith('/diagnostics') ||
      this.url().startsWith('/tablet'),
  );
  /** The factory's name; this computer's name while membership is not known. */
  protected readonly factoryName = computed(() =>
    this.onWelcome() ? null : (this.factory.factory()?.name ?? this.node.node()?.name ?? null),
  );
  protected readonly peersInSync = computed(() => this.peers.peers().filter((p) => p.status === 'online').length);
  /** In sync, looking for peers or isolated; null until the mesh is known, and on /welcome. */
  protected readonly sync = computed<SyncState | null>(() => {
    if (this.onWelcome() || !this.mesh.mesh()) return null;
    if (this.mesh.isolated()) return 'isolated';
    return this.peersInSync() > 0 ? 'in-sync' : 'searching';
  });
  protected readonly loading = computed(() => !this.onWelcome() && this.node.state() === 'loading');

  constructor() {
    inject(ThemeService);
    inject(JobStatusAnnouncer);
    inject(JobToasts);
    inject(RealtimeEvents).start();
    this.node.load();
  }

  protected openClients(): void {
    void this.router.navigateByUrl('/settings/clients');
  }

  protected openSettings(): void {
    void this.router.navigateByUrl('/settings');
  }

  protected openNewJob(): void {
    this.newJob.open();
  }
}
