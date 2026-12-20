import { TestBed } from '@angular/core/testing';
import { ComputerRow, ComputersTable } from './computers-table';

const ROWS: ComputerRow[] = [
  {
    name: "Ada's MacBook Pro", state: 'running', self: true, status: 'Running',
    job: { id: '7a41', title: 'Add rate limiting to /api/payments' }, busy: 1, slots: 2, cpu: 69, latencyMs: null,
  },
  { name: "Kofi's ThinkPad", state: 'running', status: 'Running', job: { id: '9c02', title: 'Implement CSV export' }, busy: 1, slots: 1, cpu: 86, latencyMs: 3 },
  { name: "Lena's MacBook Air", state: 'offline', status: 'Offline · last seen 2 h ago', busy: 0, slots: 1, cpu: null, latencyMs: null },
  { name: "Old PC", state: 'incompatible', status: 'Incompatible version 2 - update Tutti on this computer', statusTone: 'warning', busy: 0, slots: 1, cpu: 4, latencyMs: 12 },
];

async function render() {
  const fixture = TestBed.createComponent(ComputersTable);
  fixture.componentRef.setInput('computers', ROWS);
  fixture.componentRef.setInput('caption', 'Computers in Studio');
  await fixture.whenStable();
  const table = (fixture.nativeElement as HTMLElement).querySelector('table')!;
  const rows = [...table.querySelectorAll('tbody tr')] as HTMLTableRowElement[];
  return { fixture, table, rows };
}

describe('ComputersTable', () => {
  it('is a native table with a hidden caption and Computer, Slots, CPU and Latency heads', async () => {
    const { table, rows } = await render();
    expect(table.classList).toContain('computers-table');
    const caption = table.querySelector('caption')!;
    expect(caption.textContent?.trim()).toBe('Computers in Studio');
    expect(caption.classList).toContain('visually-hidden');
    const heads = [...table.querySelectorAll('thead th')];
    expect(heads.map((h) => h.textContent?.trim())).toEqual(['Computer', 'Slots', 'CPU', 'Latency']);
    expect(heads.every((h) => h.getAttribute('scope') === 'col')).toBe(true);
    expect(heads[1].classList).toContain('computers-table__head--slots');
    expect(heads[2].classList).toContain('computers-table__head--cpu');
    expect(heads[3].classList).toContain('computers-table__head--latency');
    expect(rows.length).toBe(4);
  });

  it('shows the status dot, the name in <bdi>, "this computer", the status line, slots, CPU and latency', async () => {
    const { rows } = await render();
    const [ada, kofi] = rows;
    expect(ada.querySelector('tutti-status-dot')?.classList).toContain('status-dot--running');
    expect(ada.querySelector('.computers-table__name bdi')?.textContent).toBe("Ada's MacBook Pro");
    expect(ada.querySelector('.computers-table__self')?.textContent?.trim()).toBe('this computer');
    expect(kofi.querySelector('.computers-table__self')).toBeNull();
    expect(ada.querySelector('.computers-table__status')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      'Running Add rate limiting to /api/payments',
    );
    expect(ada.querySelector('tutti-slots')?.getAttribute('aria-label')).toBe('1 of 2 slots busy');
    const cpu = ada.querySelector('.computers-table__cell--cpu tutti-meter')!;
    expect(cpu.getAttribute('aria-label')).toBe("Ada's MacBook Pro CPU");
    expect(cpu.getAttribute('aria-valuenow')).toBe('69');
    expect(ada.querySelector('.computers-table__cell--latency')?.textContent?.trim()).toBe('local');
    expect(kofi.querySelector('.computers-table__cell--latency')?.textContent?.trim()).toBe('3ms');
  });

  it('dims offline rows, which cannot be selected, and tones warning status lines', async () => {
    const { fixture, rows } = await render();
    const lena = rows[2];
    expect(lena.classList).toContain('computers-table__row--offline');
    expect(lena.querySelector('.computers-table__name')?.classList).toContain('computers-table__name--offline');
    expect(lena.querySelector('.computers-table__cell--latency')?.textContent?.trim()).toBe('—');
    // MP ComputerRow: an offline computer shows a dash for slots, not its pips.
    expect(lena.querySelector('tutti-slots')).toBeNull();
    expect(lena.querySelector('.computers-table__none')?.textContent?.trim()).toBe('—');
    expect(lena.hasAttribute('tabindex')).toBe(false);
    lena.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toBeNull();
    expect(rows[3].querySelector('.computers-table__status')?.classList).toContain('computers-table__status--warning');
  });

  it('selects a row by click or Enter and clears it when chosen again', async () => {
    const { fixture, rows } = await render();
    const kofi = rows[1];
    expect(kofi.getAttribute('aria-selected')).toBe('false');
    expect(kofi.getAttribute('tabindex')).toBe('0');
    kofi.click();
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toBe("Kofi's ThinkPad");
    expect(kofi.getAttribute('aria-selected')).toBe('true');
    kofi.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    await fixture.whenStable();
    expect(fixture.componentInstance.selected()).toBeNull();
  });

  it('opens the running job from its link without selecting the row', async () => {
    const { fixture, rows } = await render();
    const opened: string[] = [];
    fixture.componentInstance.jobOpen.subscribe((id) => opened.push(id));
    const link = rows[1].querySelector('.computers-table__status a') as HTMLAnchorElement;
    expect(link.textContent?.trim()).toBe('Implement CSV export');
    link.click();
    await fixture.whenStable();
    expect(opened).toEqual(['9c02']);
    expect(fixture.componentInstance.selected()).toBeNull();
  });
});
