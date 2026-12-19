import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** In sync with peers, looking for peers, or isolated with no network. */
export type SyncState = 'in-sync' | 'searching' | 'isolated';

/**
 * The header's mono pill (Magic Patterns SyncPill): the multicast group and how many peers are
 * in sync. Green pings in sync, amber pings while looking, amber is still when isolated.
 * Static text; the page's live region announces changes. Hidden under 768 px.
 */
@Component({
  selector: 'tutti-sync-pill',
  templateUrl: './sync-pill.html',
  styleUrl: './sync-pill.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'sync-pill' },
})
export class SyncPill {
  readonly state = input.required<SyncState>();
  /** The multicast group, as "239.42.0.7:5310". */
  readonly multicast = input('');
  /** Peers in sync. */
  readonly peers = input(0);

  protected readonly value = computed(() => {
    switch (this.state()) {
      case 'in-sync':
        return `${this.peers()} ${this.peers() === 1 ? 'peer' : 'peers'} in sync`;
      case 'searching':
        return 'looking for peers…';
      default:
        return 'isolated · jobs run here';
    }
  });
}
