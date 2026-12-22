import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  Banner,
  Button,
  FaultActionRequest,
  FaultItem,
  FaultList,
  Select,
  SelectOption,
  StatusEntry,
  StatusStrip,
  TextField,
} from '@tutti/components';

@Component({
  standalone: true,
  imports: [StatusStrip, Banner, Button, Select, TextField, FaultList],
  templateUrl: './faults.spec.host.html',
})
class FaultsHost {
  readonly statusEntries = signal<readonly StatusEntry[]>([
    { id: 'endpoint', label: 'Endpoint: Online', priority: 1 },
    { id: 'saves', label: 'Save failures: 1', priority: 2 },
    { id: 'fps', label: '60 fps', priority: 3 },
  ]);
  readonly noticeVisible = signal(true);
  readonly operatorOptions: readonly SelectOption[] = [
    { value: 'go', label: 'GO' },
    { value: 'no-go', label: 'NO-GO' },
  ];
  readonly operatorStatus = signal('go');
  readonly pollDraft = signal('Ready for dispatch?');
  readonly activePoll = signal('');

  readonly faults = signal<readonly FaultItem[]>([
    {
      id: 'F-104',
      name: 'Thermal limit exceeded',
      severity: 'critical',
      system: 'Node M5',
      timestamp: '2026-12-22T20:50:00Z',
      acknowledged: false,
      shelved: false,
      triggerValue: '94 °C',
    },
    {
      id: 'F-099',
      name: 'Peer latency high',
      severity: 'warning',
      system: 'Mesh',
      timestamp: '2026-12-22T20:48:00Z',
      acknowledged: true,
      shelved: false,
      triggerValue: '420 ms',
    },
  ]);

  readonly selectedFaultId = signal<string | null>('F-104');
  readonly canAcknowledge = signal(true);
  readonly canShelve = signal(true);
  readonly pendingFaultIds = signal<readonly string[]>([]);
  readonly actionErrors = signal<Readonly<Record<string, string>>>({});
  readonly ackSubmissions = signal(0);
  readonly rejectShelve = signal(false);

  onAcknowledge(req: FaultActionRequest): void {
    this.ackSubmissions.update((n) => n + 1);
    this.pendingFaultIds.update((ids) => [...ids, req.faultId]);
  }

  completeAcknowledge(faultId: string): void {
    this.pendingFaultIds.update((ids) => ids.filter((id) => id !== faultId));
    this.faults.update((list) =>
      list.map((f) => (f.id === faultId ? { ...f, acknowledged: true } : f)),
    );
  }

  onShelve(req: FaultActionRequest): void {
    if (this.rejectShelve()) {
      this.actionErrors.set({ [req.faultId]: 'Shelve rejected by operator policy.' });
      return;
    }
    this.faults.update((list) =>
      list.map((f) => (f.id === req.faultId ? { ...f, shelved: !f.shelved } : f)),
    );
  }
}

describe('Live fault list and operational indicators (L2-234)', () => {
  it('lets a read-only operator focus a fault name and open its details without changing state', () => {
    const fixture = TestBed.createComponent(FaultsHost);
    const host = fixture.componentInstance;
    host.canAcknowledge.set(false);
    host.canShelve.set(false);
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    const name = el.querySelector<HTMLButtonElement>('tbody tr:nth-child(2) td:nth-child(2) button');
    expect(name?.textContent?.trim()).toBe('Peer latency high');
    name!.focus();
    expect(document.activeElement).toBe(name);
    name!.click();
    fixture.detectChanges();

    expect(host.selectedFaultId()).toBe('F-099');
    expect(el.querySelector('[tutti-description-list]')?.textContent).toContain('420 ms');
    expect(host.ackSubmissions()).toBe(0);
    expect(host.faults()[1].shelved).toBe(false);
  });

  it('composes Table and DescriptionList, prevents duplicate submissions while pending, handles accepted/rejected actions, permissions and operational controls', () => {
    TestBed.configureTestingModule({ imports: [FaultsHost] });
    const fixture = TestBed.createComponent(FaultsHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const el: HTMLElement = fixture.nativeElement;

    // Composes unchanged Table, DescriptionList, StatusStrip and Banner
    expect(el.querySelector('tutti-fault-list tutti-table')).not.toBeNull();
    expect(el.querySelector('tutti-fault-list [tutti-description-list]')).not.toBeNull();
    expect(el.querySelector('tutti-status-strip')?.textContent).toContain('Endpoint: Online');
    expect(el.querySelector('tutti-status-strip')?.textContent).toContain('60 fps');

    // Operational poll question & notice dismissal using existing controls
    el.querySelector<HTMLButtonElement>('[data-poll-submit]')!.click();
    el.querySelector<HTMLButtonElement>('tutti-banner button')!.click();
    fixture.detectChanges();
    expect(el.querySelector('[data-active-poll]')?.textContent).toContain('Ready for dispatch?');
    expect(el.querySelector('tutti-banner')).toBeNull();

    // Acknowledge enters pending state and blocks duplicate clicks
    const ackBtn = el.querySelector<HTMLButtonElement>('[data-fault-ack="F-104"]')!;
    ackBtn.click();
    fixture.detectChanges();
    expect(ackBtn.disabled).toBe(true);
    ackBtn.click();
    fixture.detectChanges();
    expect(host.ackSubmissions()).toBe(1);

    // Accepted acknowledge updates row and details
    host.completeAcknowledge('F-104');
    fixture.detectChanges();
    expect(el.querySelector('tutti-fault-list')?.textContent).toContain('Acknowledged');

    // Rejected shelve displays error cleanly without losing selection
    host.rejectShelve.set(true);
    el.querySelector<HTMLButtonElement>('[data-fault-shelve="F-104"]')!.click();
    fixture.detectChanges();
    expect(el.querySelector('tutti-fault-list')?.textContent).toContain('Shelve rejected by operator policy');
    expect(host.selectedFaultId()).toBe('F-104');

    // Permission restriction disables shelve button
    host.canShelve.set(false);
    fixture.detectChanges();
    expect(el.querySelector<HTMLButtonElement>('[data-fault-shelve="F-104"]')!.disabled).toBe(true);
  });
});
