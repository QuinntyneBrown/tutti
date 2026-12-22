import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { ChoiceCards, NearbyFactories, WelcomeLayout, type ChoiceCard, type NearbyFactory } from '@tutti/components';
import { CreateFactoryDialog } from '../create-factory-dialog/create-factory-dialog';
import { JoinFactoryDialog } from '../join-factory-dialog/join-factory-dialog';
import { MeshStore } from '../../core/mesh-store';

/** The default multicast group and port (L2 protocol constants), until GET /api/health answers. */
const DEFAULT_GROUP = '239.255.77.77:47700';

/**
 * The welcome page (L2-035, MP Welcome screen): the library welcome layout with the two
 * choices and the factories found on this network, and the Create and Join dialogs.
 */
@Component({
  selector: 'app-welcome-page',
  imports: [WelcomeLayout, ChoiceCards, NearbyFactories, CreateFactoryDialog, JoinFactoryDialog],
  templateUrl: './welcome-page.html',
  styleUrl: './welcome-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WelcomePage {
  protected readonly choices: readonly ChoiceCard[] = [
    {
      id: 'create',
      icon: 'plus',
      title: 'Create a factory',
      text: 'Start a new factory on this computer and invite the others with a join code.',
      action: 'Create a factory',
      primary: true,
    },
    {
      id: 'join',
      icon: 'key-round',
      title: 'Join a factory',
      text: 'Already have a factory? Paste the join code from any computer in it.',
      action: 'Join with a code',
    },
  ];
  private readonly mesh = inject(MeshStore);
  /** The multicast group and Wi-Fi this computer listens on, from GET /api/health (L2-035 AC5). */
  protected readonly listen = computed(() => {
    const group = this.mesh.mesh()?.group ?? DEFAULT_GROUP;
    const wifi = this.mesh.mesh()?.wifi;
    return wifi ? `listening on ${group} · ${wifi}` : `listening on ${group}`;
  });

  constructor() {
    this.mesh.load();
  }
  /**
   * Factories announced on this network, by name and online count only (AC4).
   * No API lists them yet: announcements are encrypted with each factory's key, so a computer in
   * no factory cannot read them. The list shows its empty state.
   */
  protected readonly nearby = signal<readonly NearbyFactory[]>([]);
  protected readonly creating = signal(false);
  /** `?join=1` opens the join dialog at once, as the "Enter join code" banner does (L2-007 AC3). */
  protected readonly joining = signal(inject(ActivatedRoute).snapshot.queryParamMap.has('join'));

  protected choose(id: string): void {
    (id === 'create' ? this.creating : this.joining).set(true);
  }
}
