import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { Button } from '../button/button';
import { DescriptionList } from '../description-list/description-list';
import { Fact } from '../fact/fact';
import { Table } from '../table/table';

export type FaultSeverity = 'watch' | 'warning' | 'critical';
export type FaultFilter = 'all' | 'active' | 'acknowledged' | 'shelved';

export interface FaultItem {
  readonly id: string;
  readonly name: string;
  readonly severity: FaultSeverity;
  readonly system: string;
  readonly timestamp: string;
  readonly acknowledged: boolean;
  readonly shelved: boolean;
  readonly triggerValue?: string;
}

export interface FaultActionRequest {
  readonly faultId: string;
  readonly action: 'acknowledge' | 'shelve';
}

@Component({
  selector: 'tutti-fault-list',
  standalone: true,
  imports: [Table, DescriptionList, Fact, Button],
  templateUrl: './fault-list.html',
  styleUrl: './fault-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FaultList {
  readonly faults = input<readonly FaultItem[]>([]);
  readonly selectedFaultId = input<string | null>(null);
  readonly canAcknowledge = input<boolean>(true);
  readonly canShelve = input<boolean>(true);
  readonly pendingFaultIds = input<readonly string[]>([]);
  readonly actionErrors = input<Readonly<Record<string, string>>>({});

  readonly selectedFaultIdChange = output<string>();
  readonly acknowledgeRequest = output<FaultActionRequest>();
  readonly shelveRequest = output<FaultActionRequest>();

  readonly filter = signal<FaultFilter>('all');

  readonly filteredFaults = computed(() => {
    const f = this.filter();
    return this.faults().filter((item) => {
      if (f === 'active') return !item.acknowledged && !item.shelved;
      if (f === 'acknowledged') return item.acknowledged;
      if (f === 'shelved') return item.shelved;
      return true;
    });
  });

  readonly selectedFault = computed<FaultItem | null>(() => {
    const id = this.selectedFaultId();
    if (!id) return null;
    return this.faults().find((f) => f.id === id) ?? null;
  });

  isPending(faultId: string): boolean {
    return this.pendingFaultIds().includes(faultId);
  }

  errorFor(faultId: string): string | null {
    return this.actionErrors()[faultId] ?? null;
  }

  select(id: string): void {
    this.selectedFaultIdChange.emit(id);
  }

  requestAcknowledge(fault: FaultItem, event: Event): void {
    event.stopPropagation();
    if (!this.canAcknowledge() || fault.acknowledged || this.isPending(fault.id)) return;
    this.acknowledgeRequest.emit({ faultId: fault.id, action: 'acknowledge' });
  }

  requestShelve(fault: FaultItem, event: Event): void {
    event.stopPropagation();
    if (!this.canShelve() || this.isPending(fault.id)) return;
    this.shelveRequest.emit({ faultId: fault.id, action: 'shelve' });
  }

  statusText(fault: FaultItem): string {
    const parts: string[] = [];
    if (fault.acknowledged) parts.push('Acknowledged');
    else parts.push('Unacknowledged');
    if (fault.shelved) parts.push('Shelved');
    return parts.join(' · ');
  }
}
