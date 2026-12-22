import { Component, computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ActivityInspectorView,
  ActivityUpdateRequest,
  GanttView,
  PlanActivity,
  PlanMonitoringView,
  PlanView,
  TimeListView,
  TimelineBounds,
} from '@tutti/components';

const BASE = Date.UTC(2026, 11, 22, 12, 0, 0);
const MIN = 60_000;

@Component({
  standalone: true,
  imports: [PlanView, GanttView, TimeListView, ActivityInspectorView, PlanMonitoringView],
  templateUrl: './plans.spec.host.html',
})
class PlansHost {
  readonly bounds = signal<TimelineBounds>({ start: BASE, end: BASE + 60 * MIN });
  readonly nowMs = signal(BASE + 20 * MIN);
  readonly readOnly = signal(false);
  readonly rejectUpdates = signal(false);
  readonly updateError = signal<string | null>(null);
  readonly selectedActivityId = signal<string | null>('a2');

  readonly activities = signal<readonly PlanActivity[]>([
    { id: 'a1', group: 'Prep', name: 'Checkout', start: BASE, end: BASE + 20 * MIN, status: 'completed', progress: 100 },
    { id: 'a2', group: 'Build', name: 'Compile', start: BASE + 20 * MIN, end: BASE + 40 * MIN, status: 'in-progress', progress: 50 },
    { id: 'a3', group: 'Release', name: 'Deploy', start: BASE + 45 * MIN, end: BASE + 55 * MIN, status: 'planned', progress: 0 },
  ]);

  readonly selectedActivity = computed(
    () => this.activities().find((a) => a.id === this.selectedActivityId()) ?? null,
  );

  applyUpdate(req: ActivityUpdateRequest): void {
    if (this.rejectUpdates()) {
      this.updateError.set('Update rejected by host policy.');
      return;
    }
    this.updateError.set(null);
    this.activities.update((list) =>
      list.map((a) =>
        a.id === req.id
          ? { ...a, status: req.status, end: a.start + req.durationMinutes * MIN, progress: req.progress }
          : a,
      ),
    );
  }
}

describe('Plans, Gantt charts, time lists and inspectors (L2-232)', () => {
  it('agrees across views on boundary temporal states, propagates host edits, reports filtered selections, read-only mode and rejected updates', () => {
    TestBed.configureTestingModule({ imports: [PlansHost] });
    const fixture = TestBed.createComponent(PlansHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const el: HTMLElement = fixture.nativeElement;

    // Boundary check at now = BASE + 20m: a1 (end=20m) is past, a2 (start=20m) is current, a3 is upcoming
    expect(el.querySelector('tutti-plan-monitoring-view')?.textContent).toContain('1 past');
    expect(el.querySelector('tutti-plan-monitoring-view')?.textContent).toContain('1 current');
    expect(el.querySelector('tutti-plan-monitoring-view')?.textContent).toContain('1 upcoming');

    // Update selected activity a2 via ActivityInspectorView (status -> completed, duration -> 30m, progress -> 100)
    const statusSel = el.querySelector<HTMLSelectElement>('[data-insp-status]')!;
    statusSel.value = 'completed';
    statusSel.dispatchEvent(new Event('change'));
    const durInput = el.querySelector<HTMLInputElement>('[data-insp-duration]')!;
    durInput.value = '30';
    durInput.dispatchEvent(new Event('input'));
    const progInput = el.querySelector<HTMLInputElement>('[data-insp-progress]')!;
    progInput.value = '100';
    progInput.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('[data-insp-save]')!.click();
    fixture.detectChanges();

    expect(el.querySelector('tutti-gantt-view')?.textContent).toContain('30m');
    expect(el.querySelector('tutti-time-list-view')?.textContent).toContain('30m');
    expect(el.querySelector('tutti-plan-monitoring-view')?.textContent).toContain('2 completed');

    // Rejected host update shows error without mutating committed activity
    host.rejectUpdates.set(true);
    statusSel.value = 'aborted';
    statusSel.dispatchEvent(new Event('change'));
    el.querySelector<HTMLButtonElement>('[data-insp-save]')!.click();
    fixture.detectChanges();
    expect(el.querySelector('tutti-activity-inspector-view')?.textContent).toContain('Update rejected by host policy');
    expect(host.selectedActivity()!.status).toBe('completed');

    // Filtered-out selection notice in TimeListView
    const filterSel = el.querySelector<HTMLSelectElement>('[data-timelist-temporal]')!;
    filterSel.value = 'upcoming';
    filterSel.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(el.querySelector('tutti-time-list-view')?.textContent).toContain('Selected activity is hidden');

    // Read-only mode disables inspector save
    host.readOnly.set(true);
    fixture.detectChanges();
    expect(el.querySelector<HTMLButtonElement>('[data-insp-save]')!.disabled).toBe(true);
  });
});
