import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { Banner, type ToastTone } from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';

/** How long "Back in sync" stays before it clears. */
export const BACK_IN_SYNC_MS = 10_000;

interface MeshBanner {
  readonly id: string;
  readonly tone: ToastTone;
  readonly text: string;
  readonly action?: string;
  readonly act?: () => void;
}

/**
 * The factory-wide banners under the header (MP Factory `banner` states, issue 067), most urgent
 * first: the secret changed (L2-007 AC3), a peer on an incompatible version (L2-013), a peer whose
 * clock is off (L2-012 AC3), lost contact with every peer (L2-009), back in sync, and the secret
 * rotated by another member (L2-007). Each stays while its condition holds.
 */
@Component({
  selector: 'app-mesh-banners',
  imports: [Banner],
  templateUrl: './mesh-banners.html',
  styleUrl: './mesh-banners.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeshBanners {
  private readonly factory = inject(FactoryStore);
  private readonly peers = inject(PeersStore);
  private readonly node = inject(NodeInfoStore);
  private readonly router = inject(Router);

  /** Some peer was online since the page opened, so losing them all is news. */
  private readonly hadPeers = signal(false);
  /** How many computers answered again after contact was lost; null when there is no news. */
  private readonly backInSync = signal<number | null>(null);
  private timer: ReturnType<typeof setTimeout> | null = null;

  private readonly online = computed(() => this.peers.peers().filter((p) => p.status === 'online').length);
  private readonly looking = computed(() => this.hadPeers() && this.peers.peers().length > 0 && this.online() === 0);

  protected readonly banners = computed<MeshBanner[]>(() => {
    const factory = this.factory.factory();
    const name = factory?.name ?? 'the factory';
    const list: MeshBanner[] = [];
    if (factory?.status === 'secret-changed') {
      list.push({
        id: 'secret-changed',
        tone: 'danger',
        text: `Factory secret changed - enter a new join code to rejoin ${name}.`,
        action: 'Enter join code',
        act: () => void this.router.navigate(['/welcome'], { queryParams: { join: 1 } }),
      });
    }
    for (const p of this.peers.peers()) {
      const who = p.name || 'A computer';
      if (p.status === 'incompatible') {
        list.push({
          id: `incompatible-${p.nodeId}`,
          tone: 'warning',
          text: `${who} runs an incompatible version of Tutti (protocol ${p.protocolVersion}). Update Tutti on that computer to bring it back.`,
        });
      } else if (p.clockSkew) {
        list.push({
          id: `skew-${p.nodeId}`,
          tone: 'warning',
          text: `${who}'s clock is more than 2 minutes off this computer's. Its messages are ignored until the clocks agree.`,
        });
      }
    }
    if (this.looking()) {
      list.push({
        id: 'looking',
        tone: 'warning',
        text: `Lost contact with the other computers in ${name}. Looking for them on the network; jobs keep running here.`,
      });
    }
    // L2-279: this computer takes no new jobs until the update is in.
    const update = this.node.node()?.update;
    if (update?.jobs.length) {
      const waits = update.jobs.length === 1 ? '1 job' : `${update.jobs.length} jobs`;
      list.push({
        id: 'update-waiting',
        tone: 'info',
        text: `An update is waiting for ${waits}. New work goes to other computers until it is installed.`,
        action: 'Show jobs',
        act: () => void this.router.navigateByUrl('/settings'),
      });
    }
    const back = this.backInSync();
    if (back !== null) {
      list.push({ id: 'back-in-sync', tone: 'success', text: `Back in sync with ${back} ${back === 1 ? 'computer' : 'computers'}.` });
    }
    if (this.factory.rotated() && factory?.status !== 'secret-changed') {
      list.push({
        id: 'secret-rotated',
        tone: 'info',
        text: 'The factory secret was rotated. Computers that were offline will need the new join code.',
        action: 'Show join code',
        act: () => {
          this.factory.rotated.set(false);
          void this.router.navigateByUrl('/settings');
        },
      });
    }
    return list;
  });

  constructor() {
    let wasLooking = false;
    effect(() => {
      const online = this.online();
      const looking = this.looking();
      untracked(() => {
        if (online > 0) this.hadPeers.set(true);
        if (looking) this.clearBackInSync();
        else if (wasLooking && online > 0) this.showBackInSync(online);
        wasLooking = looking;
      });
    });
    inject(DestroyRef).onDestroy(() => this.clearBackInSync());
  }

  private showBackInSync(online: number): void {
    this.clearBackInSync();
    this.backInSync.set(online);
    this.timer = setTimeout(() => this.backInSync.set(null), BACK_IN_SYNC_MS);
  }

  private clearBackInSync(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
    this.backInSync.set(null);
  }
}
