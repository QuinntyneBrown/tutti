import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  input,
  model,
  output,
  signal,
  untracked,
} from '@angular/core';
import { Badge } from '../badge/badge';
import { Button } from '../button/button';
import { Checkbox } from '../checkbox/checkbox';
import { DescriptionList } from '../description-list/description-list';
import { Fact } from '../fact/fact';
import { Menu, type MenuEntry } from '../menu/menu';
import { Table } from '../table/table';
import { TextField } from '../text-field/text-field';
import type { TimeBounds } from '../time-conductor/time-conductor';

export type TelemetryLimitState = 'nominal' | 'warning' | 'danger';

export interface StreamingColumn {
  readonly key: string;
  readonly label: string;
  readonly numeric?: boolean;
  readonly visible?: boolean;
  readonly sortable?: boolean;
}

export interface StreamingRow {
  readonly id: string;
  readonly timestamp: number;
  readonly values: Readonly<Record<string, string | number | null | undefined>>;
  readonly limit?: TelemetryLimitState;
  readonly stale?: boolean;
  readonly source?: string;
}

export interface StreamingTableSort {
  readonly key: string;
  readonly direction: 'asc' | 'desc';
}

export interface StreamingTableAction {
  readonly id: string;
  readonly rows: readonly StreamingRow[];
}

interface ColumnState {
  readonly key: string;
  readonly visible: boolean;
}

/**
 * Streaming telemetry table (L2-222): composes unchanged Table, Menu, Checkbox and
 * DescriptionList for live and historical rows with pause/resume buffering, filtering,
 * sorting, marking, column visibility/ordering and datum inspection.
 */
@Component({
  selector: 'tutti-streaming-table',
  imports: [Badge, Button, Checkbox, DescriptionList, Fact, Menu, Table, TextField],
  templateUrl: './streaming-table.html',
  styleUrl: './streaming-table.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StreamingTable {
  readonly caption = input.required<string>();
  readonly columns = input.required<readonly StreamingColumn[]>();
  readonly rows = input<readonly StreamingRow[]>([]);
  readonly bounds = input<TimeBounds | null>(null);
  readonly maxRows = input<number>(500);

  readonly paused = model<boolean>(false);
  readonly markedIds = model<readonly string[]>([]);
  readonly selectedId = model<string | null>(null);
  readonly action = output<StreamingTableAction>();

  protected readonly query = signal('');
  protected readonly sort = signal<StreamingTableSort>({ key: '__timestamp', direction: 'asc' });
  protected readonly columnsOpen = signal(false);
  private readonly columnStates = signal<readonly ColumnState[]>([]);
  private readonly snapshot = signal<readonly StreamingRow[]>([]);

  protected readonly menuItems: readonly MenuEntry[] = [
    { id: 'export-visible', label: 'Export visible rows' },
    { id: 'export-marked', label: 'Export marked rows' },
    { divider: true },
    { id: 'clear-marks', label: 'Clear marks' },
    { id: 'reset-columns', label: 'Reset columns' },
  ];

  constructor() {
    effect(() => {
      const cols = this.columns();
      const prev = untracked(this.columnStates);
      const prevMap = new Map(prev.map((c) => [c.key, c.visible]));
      const orderedKeys = prev.map((c) => c.key).filter((k) => cols.some((c) => c.key === k));
      for (const c of cols) {
        if (!orderedKeys.includes(c.key)) orderedKeys.push(c.key);
      }
      this.columnStates.set(
        orderedKeys.map((key) => ({
          key,
          visible: prevMap.get(key) ?? cols.find((c) => c.key === key)?.visible ?? true,
        })),
      );
    });

    effect(() => {
      const live = this.rows();
      if (!this.paused()) {
        this.snapshot.set(live);
      }
    });
  }

  protected readonly configuredColumns = computed(() => {
    const byKey = new Map(this.columns().map((c) => [c.key, c]));
    return this.columnStates()
      .map((s) => {
        const def = byKey.get(s.key);
        return def ? { ...def, visible: s.visible } : null;
      })
      .filter((c): c is StreamingColumn & { visible: boolean } => c !== null);
  });

  protected readonly visibleColumns = computed(() =>
    this.configuredColumns().filter((c) => c.visible),
  );

  protected readonly activeRows = computed(() => {
    const base = this.paused() ? this.snapshot() : this.rows();
    const limit = Math.max(1, this.maxRows());
    return base.length > limit ? base.slice(base.length - limit) : base;
  });

  protected readonly bufferedCount = computed(() => {
    if (!this.paused()) return 0;
    const snapIds = new Set(this.snapshot().map((r) => r.id));
    return this.rows().filter((r) => !snapIds.has(r.id)).length;
  });

  protected readonly markedSet = computed(() => new Set(this.markedIds()));

  protected readonly displayedRows = computed(() => {
    const b = this.bounds();
    const q = this.query().trim().toLowerCase();
    const visible = this.visibleColumns();
    const sortState = this.sort();

    const filtered = this.activeRows().filter((row) => {
      if (b && (row.timestamp < b.start || row.timestamp > b.end)) return false;
      if (!q) return true;
      if (row.source?.toLowerCase().includes(q)) return true;
      if (this.stateText(row).toLowerCase().includes(q)) return true;
      return visible.some((col) => {
        const val = row.values[col.key];
        return val !== null && val !== undefined && String(val).toLowerCase().includes(q);
      });
    });

    return [...filtered].sort((a, bRow) => {
      const cmp = compareRows(a, bRow, sortState.key);
      return sortState.direction === 'asc' ? cmp : -cmp;
    });
  });

  protected readonly selectedRow = computed(() => {
    const id = this.selectedId();
    if (!id) return null;
    return this.activeRows().find((r) => r.id === id) ?? null;
  });

  protected togglePause(): void {
    const next = !this.paused();
    if (next) this.snapshot.set(this.rows());
    this.paused.set(next);
  }

  protected toggleSort(key: string): void {
    const current = this.sort();
    this.sort.set({
      key,
      direction: current.key === key && current.direction === 'asc' ? 'desc' : 'asc',
    });
  }

  protected sortAria(key: string): 'ascending' | 'descending' | 'none' {
    const current = this.sort();
    if (current.key !== key) return 'none';
    return current.direction === 'asc' ? 'ascending' : 'descending';
  }

  protected toggleColumnVisibility(key: string, visible: boolean): void {
    this.columnStates.update((list) =>
      list.map((c) => (c.key === key ? { ...c, visible } : c)),
    );
  }

  protected moveColumn(key: string, delta: -1 | 1): void {
    this.columnStates.update((list) => {
      const idx = list.findIndex((c) => c.key === key);
      const next = idx + delta;
      if (idx < 0 || next < 0 || next >= list.length) return list;
      const copy = [...list];
      const [item] = copy.splice(idx, 1);
      copy.splice(next, 0, item);
      return copy;
    });
  }

  protected toggleMark(id: string): void {
    const current = this.markedIds();
    this.markedIds.set(
      current.includes(id) ? current.filter((x) => x !== id) : [...current, id],
    );
  }

  protected selectRow(id: string): void {
    this.selectedId.set(this.selectedId() === id ? null : id);
  }

  protected onMenuAction(id: string): void {
    if (id === 'clear-marks') {
      this.markedIds.set([]);
      return;
    }
    if (id === 'reset-columns') {
      this.columnStates.set(
        this.columns().map((c) => ({ key: c.key, visible: c.visible ?? true })),
      );
      return;
    }
    if (id === 'export-marked') {
      const marks = this.markedSet();
      this.action.emit({ id, rows: this.displayedRows().filter((r) => marks.has(r.id)) });
      return;
    }
    this.action.emit({ id, rows: this.displayedRows() });
  }

  protected formatCell(value: string | number | null | undefined): string {
    if (value === null || value === undefined || value === '') return '—';
    return String(value);
  }

  protected formatTime(ms: number): string {
    return new Date(ms).toISOString().slice(11, 19) + ' UTC';
  }

  protected stateText(row: StreamingRow): string {
    const parts: string[] = [];
    if (row.limit === 'danger') parts.push('Critical');
    else if (row.limit === 'warning') parts.push('Warning');
    if (row.stale) parts.push('Stale');
    return parts.length ? parts.join(' · ') : 'Nominal';
  }

  protected stateTone(row: StreamingRow): 'neutral' | 'warning' | 'danger' {
    if (row.limit === 'danger') return 'danger';
    if (row.limit === 'warning') return 'warning';
    return 'neutral';
  }
}

function compareRows(a: StreamingRow, b: StreamingRow, key: string): number {
  if (key === '__timestamp') return a.timestamp - b.timestamp;
  if (key === '__source') return (a.source ?? '').localeCompare(b.source ?? '');
  const va = a.values[key];
  const vb = b.values[key];
  if (va == null && vb == null) return 0;
  if (va == null) return 1;
  if (vb == null) return -1;
  if (typeof va === 'number' && typeof vb === 'number') return va - vb;
  return String(va).localeCompare(String(vb));
}
