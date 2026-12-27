import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DOCUMENT, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button, Icon, InlineMessage, SegmentedControl, Switch, ThemeService, TouchCard, type Theme } from '@tutti/components';
import { Clock } from '../../core/clock';
import { FactoryStore } from '../../core/factory-store';
import { peerComputerOf, selfComputerOf } from '../../core/job-view';
import { JobsStore } from '../../core/jobs-store';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore } from '../../core/peers-store';
import { TabletMode, type Side, type TextSize } from '../../core/tablet-mode';
import { THIS_DEVICE } from '../../core/this-device';
import { AcceptJobsDialog } from '../../settings/accept-jobs-dialog/accept-jobs-dialog';
import type { Look } from '../tablet-view';

const WORDS: Record<string, string> = { running: 'Running', idle: 'Idle', paused: 'Paused', offline: 'Offline', incompatible: 'Needs an update' };
const LOOKS: Record<string, Look> = {
  running: { icon: 'loader', tone: 'running' },
  idle: { icon: 'monitor', tone: 'quiet' },
  paused: { icon: 'pause', tone: 'warn' },
  offline: { icon: 'wifi-off', tone: 'quiet' },
  incompatible: { icon: 'triangle-alert', tone: 'warn' },
};

/** What the owner changes while they stand on a treadmill or sit on a bike (L2-302). */
@Component({
  selector: 'app-tablet-setup',
  imports: [AcceptJobsDialog, Button, Icon, InlineMessage, RouterLink, SegmentedControl, Switch, TouchCard],
  templateUrl: './tablet-setup.html',
  styleUrl: './tablet-setup.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:fullscreenchange)': 'fullScreen.set(!!document.fullscreenElement)' },
})
export class TabletSetup {
  private readonly http = inject(HttpClient);
  protected readonly node = inject(NodeInfoStore);
  /** A paired tablet has tablet mode only (L2-304). */
  protected readonly paired = inject(THIS_DEVICE) === 'paired';
  private readonly peers = inject(PeersStore);
  private readonly jobs = inject(JobsStore);
  private readonly now = inject(Clock).now;
  private readonly themes = inject(ThemeService);
  protected readonly document = inject(DOCUMENT);
  protected readonly mode = inject(TabletMode);
  protected readonly factory = inject(FactoryStore).factory;
  protected readonly theme = this.themes.theme;

  protected readonly textSizes = [
    { value: 'large', label: 'Large' },
    { value: 'larger', label: 'Larger' },
    { value: 'largest', label: 'Largest' },
  ];
  protected readonly sides = [
    { value: 'left', label: 'Left' },
    { value: 'right', label: 'Right' },
  ];
  protected readonly themeOptions = [
    { value: 'dark', label: 'Dark' },
    { value: 'light', label: 'Light' },
  ];

  protected readonly computers = computed(() => {
    const items = this.jobs.items();
    const self = this.node.node();
    const rows = [
      ...(self ? [{ id: self.nodeId, ...selfComputerOf(self, items) }] : []),
      ...this.peers.peers().map((peer) => ({ id: peer.nodeId, ...peerComputerOf(peer, items, this.now()) })),
    ];
    return rows.map((row) => {
      const jobs = row.slots ? `${row.busy} of ${row.slots} jobs` : `${row.busy} ${row.busy === 1 ? 'job' : 'jobs'}`;
      const away = row.state === 'offline' || row.state === 'incompatible';
      return {
        id: row.id,
        name: row.name,
        detail: away || row.state === 'paused' ? WORDS[row.state] : `${WORDS[row.state]} · ${jobs}`,
        look: LOOKS[row.state],
      };
    });
  });
  /** Whether this computer takes jobs; null until the node said so. */
  protected readonly accepting = computed(() => {
    const node = this.node.node();
    return node ? node.accepting !== false : null;
  });
  protected readonly pausing = signal(false);
  protected readonly pauseFailed = signal(false);
  protected readonly consent = signal(false);
  protected readonly canFullScreen = this.document.fullscreenEnabled === true;
  protected readonly fullScreen = signal(!!this.document.fullscreenElement);

  protected resize(size: unknown): void {
    this.mode.change({ textSize: size as TextSize });
  }

  protected move(side: unknown): void {
    this.mode.change({ side: side as Side });
  }

  protected paint(theme: unknown): void {
    this.themes.set(theme as Theme);
  }

  protected pause(): void {
    if (this.pausing()) return;
    this.pausing.set(true);
    this.pauseFailed.set(false);
    this.http.put('/api/node/settings', { accepting: false }).subscribe({
      next: () => this.paused(true),
      error: () => this.paused(false),
    });
  }

  private paused(ok: boolean): void {
    this.pausing.set(false);
    this.pauseFailed.set(!ok);
    // Show what the node does, whatever it answered.
    this.node.load();
  }

  protected accepted(): void {
    this.node.load();
  }

  protected toggleFullScreen(): void {
    const change = this.document.fullscreenElement
      ? this.document.exitFullscreen()
      : this.document.documentElement.requestFullscreen({ navigationUI: 'hide' });
    // The browser can refuse. The button then still says what it does.
    change.catch(() => undefined);
  }

  protected leave(): void {
    this.mode.change({ on: false });
    if (this.document.fullscreenElement) this.document.exitFullscreen().catch(() => undefined);
  }
}
