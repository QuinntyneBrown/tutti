import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Table } from './table';

@Component({ imports: [Table], templateUrl: './table.spec.host.html' })
class Host {}

describe('Table', () => {
  it('wraps a native table with a visually hidden caption and the projected rows', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;
    const wrap = root.querySelector('tutti-table')!;
    expect(wrap.classList).toContain('table-wrap');
    const table = wrap.querySelector('table.table')!;
    const caption = table.querySelector('caption')!;
    expect(caption.textContent?.trim()).toBe('Computers in Studio');
    expect(caption.classList).toContain('visually-hidden');
    expect(table.querySelectorAll('thead th[scope="col"]').length).toBe(2);
    expect(table.querySelector('tbody td')?.textContent).toBe("Kofi's ThinkPad");
  });

  it('flush drops the box and fixed sets the column widths from the heads (MP Clients)', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const wrap = (fixture.nativeElement as HTMLElement).querySelector('#flush')!;
    expect(wrap.classList).toContain('table-wrap--flush');
    expect(wrap.querySelector('table')?.classList).toContain('table--fixed');
    const plain = (fixture.nativeElement as HTMLElement).querySelector('tutti-table:not(#flush)')!;
    expect(plain.classList).not.toContain('table-wrap--flush');
    expect(plain.querySelector('table')?.classList).not.toContain('table--fixed');
  });
});
