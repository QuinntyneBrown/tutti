// Traces to: L2-222 AC1–AC3
import { TestBed } from '@angular/core/testing';
import { StreamingTable } from './streaming-table';

describe('StreamingTable', () => {
  it('opens datum details on row selection and filters by time bounds', () => {
    const fixture = TestBed.createComponent(StreamingTable);
    fixture.componentRef.setInput('caption', 'Sensors');
    fixture.componentRef.setInput('columns', [{ key: 'v', label: 'Volts', numeric: true }]);
    fixture.componentRef.setInput('rows', [
      { id: '1', timestamp: 1000, source: 'Bus A', values: { v: 12.1 } },
      { id: '2', timestamp: 5000, source: 'Bus B', values: { v: null }, stale: true },
    ]);
    fixture.detectChanges();

    const rows = fixture.nativeElement.querySelectorAll('tbody tr') as NodeListOf<HTMLTableRowElement>;
    expect(rows.length).toBe(2);
    rows[1].click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.streaming-table__detail')?.textContent).toContain('Bus B');
    expect(fixture.nativeElement.querySelector('.streaming-table__detail')?.textContent).toContain('Stale');

    fixture.componentRef.setInput('bounds', { start: 0, end: 2000 });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelectorAll('tbody tr').length).toBe(1);
  });
});
