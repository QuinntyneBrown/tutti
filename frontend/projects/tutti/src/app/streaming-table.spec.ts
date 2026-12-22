// Acceptance Test
// Traces to: L2-222 (AC1–AC4), L2-055, L2-056
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  StreamingTable,
  type StreamingColumn,
  type StreamingRow,
} from '@tutti/components';

@Component({
  imports: [StreamingTable],
  templateUrl: './streaming-table.spec.host.html',
})
class Host {
  columns: readonly StreamingColumn[] = [
    { key: 'temp', label: 'Temp (°C)', numeric: true },
    { key: 'pressure', label: 'Pressure (kPa)', numeric: true },
  ];
  rows = signal<readonly StreamingRow[]>([
    { id: 'r1', timestamp: 1_700_000_001_000, source: 'Ada', values: { temp: 84.2, pressure: 101.3 }, limit: 'warning' },
    { id: 'r2', timestamp: 1_700_000_002_000, source: 'Kofi', values: { temp: null, pressure: 99.8 }, stale: true },
    { id: 'r3', timestamp: 1_700_000_003_000, source: 'Mira', values: { temp: 96.5, pressure: 102.1 }, limit: 'danger' },
  ]);
  paused = signal(false);
  marked = signal<readonly string[]>([]);
  selected = signal<string | null>(null);
  lastAction = signal<string | null>(null);
}

describe('StreamingTable (@tutti/components)', () => {
  afterEach(() => document.body.replaceChildren());

  function setup() {
    const fixture = TestBed.createComponent(Host);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement, host: fixture.componentInstance };
  }

  it('freezes display while paused, buffers incoming rows, and preserves filter, marks and column order on resume', () => {
    const { fixture, root, host } = setup();
    expect(root.querySelectorAll('tbody tr').length).toBe(3);
    expect(root.textContent).toContain('Warning');
    expect(root.textContent).toContain('Stale');
    expect(root.textContent).toContain('Critical');
    expect(root.textContent).toContain('—');

    // Mark r1 and select r1 to inspect datum detail.
    const markBtn = root.querySelector<HTMLInputElement>('tbody tr input[type="checkbox"]')!;
    markBtn.click();
    fixture.detectChanges();
    expect(host.marked()).toEqual(['r1']);

    // Filter to Ada rows via search input.
    const filterInput = root.querySelector<HTMLInputElement>('input[type="search"]')!;
    filterInput.value = 'ada';
    filterInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(root.querySelectorAll('tbody tr').length).toBe(1);

    // Open column config, reorder Pressure before Temp.
    const colsBtn = [...root.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes('Columns'))!;
    colsBtn.click();
    fixture.detectChanges();
    const moveLeft = [...root.querySelectorAll<HTMLButtonElement>('.streaming-table__columns button')].find((b) => b.getAttribute('aria-label')?.includes('Move Pressure'))!;
    moveLeft.click();
    fixture.detectChanges();
    const headers = [...root.querySelectorAll('thead th')].map((th) => th.textContent?.trim());
    expect(headers.indexOf('Pressure (kPa)')).toBeLessThan(headers.indexOf('Temp (°C)'));

    // Pause, then stream a new row for Ada.
    const pauseBtn = [...root.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes('Pause'))!;
    pauseBtn.click();
    fixture.detectChanges();
    expect(host.paused()).toBe(true);

    host.rows.set([
      ...host.rows(),
      { id: 'r4', timestamp: 1_700_000_004_000, source: 'Ada', values: { temp: 71.0, pressure: 100.4 } },
    ]);
    fixture.detectChanges();
    // Frozen at 1 visible row matching 'ada', with 1 buffered.
    expect(root.querySelectorAll('tbody tr').length).toBe(1);
    expect(root.textContent).toContain('1 buffered');

    // Resume: now 2 matching rows appear, mark on r1 and column order survive.
    const resumeBtn = [...root.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes('Resume'))!;
    resumeBtn.click();
    fixture.detectChanges();
    expect(host.paused()).toBe(false);
    expect(root.querySelectorAll('tbody tr').length).toBe(2);
    expect(host.marked()).toEqual(['r1']);
    const headersAfter = [...root.querySelectorAll('thead th')].map((th) => th.textContent?.trim());
    expect(headersAfter.indexOf('Pressure (kPa)')).toBeLessThan(headersAfter.indexOf('Temp (°C)'));
  });
});
