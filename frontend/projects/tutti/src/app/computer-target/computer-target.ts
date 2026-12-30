import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { FormField, Select } from '@tutti/components';
import type { TargetComputer } from '../core/execution-placement';
import { PeersStore } from '../core/peers-store';

@Component({
  imports: [FormField, Select],
  selector: 'app-computer-target',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './computer-target.scss',
  templateUrl: './computer-target.html',
})
export class ComputerTarget {
  private readonly store = inject(PeersStore);
  readonly target = input<TargetComputer | null>();
  readonly disabled = input(false);
  readonly selected = output<TargetComputer>();

  constructor() {
    this.store.load();
  }

  protected readonly choices = computed(() => {
    const peers = this.store.peers().map(({ nodeId, name, status }) => ({ nodeId, name: name || nodeId, status }));
    const saved = this.target();
    if (saved && !peers.some(p => p.nodeId === saved.nodeId)) peers.push({ ...saved, status: 'offline' });
    return peers.sort((a, b) => a.name.localeCompare(b.name)).map(p => {
      const duplicate = peers.some(other => other.name === p.name && other.nodeId !== p.nodeId);
      const label = p.name + (duplicate ? ' · ' + p.nodeId : '') + (p.status === 'online' ? '' : ' · ' + p.status);
      return { label, value: p.nodeId, target: { nodeId: p.nodeId, name: p.name } };
    });
  });

  protected readonly options = computed(() => [
    { value: '', label: 'Choose a computer', disabled: true },
    ...this.choices(),
  ]);

  protected choose(id: string): void {
    const match = this.choices().find(c => c.target.nodeId === id);
    if (match) this.selected.emit(match.target);
  }
}
