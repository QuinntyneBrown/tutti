import { Component, computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  ConditionSet,
  ConditionSetView,
  ConditionWidgetView,
  DerivedSpec,
  DerivedView,
  FilterConfig,
  FilterInspectorView,
  FilterItem,
  SummaryWidgetView,
  TelemetryReadingMap,
} from '@tutti/components';

@Component({
  standalone: true,
  imports: [
    ConditionSetView,
    DerivedView,
    SummaryWidgetView,
    ConditionWidgetView,
    FilterInspectorView,
  ],
  templateUrl: './conditions.spec.host.html',
})
class ConditionsHost {
  readonly conditionSet = signal<ConditionSet>({
    id: 'thermal',
    name: 'Thermal Rules',
    defaultOutput: 'Nominal',
    defaultTone: 'success',
    conditions: [
      {
        id: 'high',
        name: 'High temp',
        trigger: 'any',
        criteria: [{ id: 'c1', source: 'cpu_temp', operator: '>', value: 80 }],
        output: 'Throttle',
        tone: 'warning',
      },
    ],
  });

  readonly liveReadings = signal<TelemetryReadingMap>({ cpu_temp: 72, limit: 100 });
  readonly testMode = signal(false);
  readonly testReadings = signal<TelemetryReadingMap>({ cpu_temp: 92, limit: 100 });
  readonly activeReadings = computed(() => (this.testMode() ? this.testReadings() : this.liveReadings()));

  readonly derivedSpec = signal<DerivedSpec>({
    label: 'Thermal Headroom',
    operation: 'subtract',
    sources: ['limit', 'cpu_temp'],
    unit: '°C',
    precision: 0,
  });

  readonly filterConfig = signal<FilterConfig>({
    scope: 'all',
    rules: [{ id: 'f1', source: 'cpu_temp', operator: 'gte', value: '75', enabled: true }],
  });

  readonly items = signal<readonly FilterItem[]>([
    { id: 'n1', source: 'cpu_temp', label: 'Mac Studio', values: { cpu_temp: 72, node: 'mac' } },
    { id: 'n2', source: 'cpu_temp', label: 'M5 Mini', values: { cpu_temp: 84, node: 'm5' } },
    { id: 'n3', source: 'cpu_temp', label: 'ThinkPad', values: { cpu_temp: 91, node: 'win' } },
  ]);

  readonly lastAction = signal<string | null>(null);
}

describe('Conditions, filters and summary widgets (L2-227)', () => {
  it('propagates criterion edits, handles test mode without mutating live data, covers missing inputs, removal and filters', () => {
    TestBed.configureTestingModule({ imports: [ConditionsHost] });
    const fixture = TestBed.createComponent(ConditionsHost);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const el: HTMLElement = fixture.nativeElement;

    // Initial live reading (72) falls back to Nominal; headroom = 100 - 72 = 28 °C; 2 of 3 items >= 75
    expect(el.querySelector('tutti-summary-widget-view')?.textContent).toContain('Nominal');
    expect(el.querySelector('tutti-condition-widget-view')?.textContent).toContain('Nominal');
    expect(el.querySelector('tutti-derived-view')?.textContent).toContain('28');
    expect(el.querySelector('tutti-filter-inspector-view')?.textContent).toContain('2 of 3');

    // Edit criterion threshold from 80 to 70 via ConditionSetView input -> immediately matches High temp -> Throttle
    const valInput = el.querySelector<HTMLInputElement>('[data-criterion-value="c1"]')!;
    valInput.value = '70';
    valInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(el.querySelector('tutti-summary-widget-view')?.textContent).toContain('Throttle');
    expect(el.querySelector('tutti-condition-widget-view')?.textContent).toContain('Throttle');

    // Trigger widget action
    el.querySelector<HTMLButtonElement>('tutti-condition-widget-view [data-widget-action]')!.click();
    fixture.detectChanges();
    expect(host.lastAction()).toBe('Throttle');

    // Enable test mode -> uses testReadings (92), leaves liveReadings (72) untouched
    el.querySelector<HTMLInputElement>('[data-test-mode-toggle]')!.click();
    fixture.detectChanges();
    expect(host.testMode()).toBe(true);
    expect(host.liveReadings()['cpu_temp']).toBe(72);
    expect(el.querySelector('tutti-derived-view')?.textContent).toContain('8');
    expect(el.querySelector('tutti-summary-widget-view')?.textContent).toContain('Test data');

    // Missing input in derived view -> renders dash and Missing input
    host.testReadings.set({ cpu_temp: 92 });
    fixture.detectChanges();
    expect(el.querySelector('tutti-derived-view')?.textContent).toContain('—');
    expect(el.querySelector('tutti-derived-view')?.textContent).toContain('Missing input');

    // Remove the condition -> falls back cleanly to Nominal
    el.querySelector<HTMLButtonElement>('[data-remove-condition="high"]')!.click();
    fixture.detectChanges();
    expect(el.querySelector('tutti-summary-widget-view')?.textContent).toContain('Nominal');
    expect(el.querySelector('tutti-condition-widget-view')?.textContent).toContain('Nominal');

    // Toggle filter rule off -> all 3 of 3 items match
    el.querySelector<HTMLInputElement>('[data-filter-enabled="f1"]')!.click();
    fixture.detectChanges();
    expect(el.querySelector('tutti-filter-inspector-view')?.textContent).toContain('3 of 3');
  });
});
