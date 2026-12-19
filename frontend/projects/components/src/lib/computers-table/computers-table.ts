import { ChangeDetectionStrategy, Component, input, model, output } from '@angular/core';
import { Latency } from '../latency/latency';
import { Meter } from '../meter/meter';
import { Slots } from '../slots/slots';
import { StatusDot, type ComputerState } from '../status-dot/status-dot';

/** One computer in the factory, already worded for display. */
export interface ComputerRow {
  readonly name: string;
  readonly state: ComputerState;
  /** This computer: tagged "this computer", latency reads "local". */
  readonly self?: boolean;
  /**
   * The status line: "Running" (followed by the job link), "Idle · macOS 15 · claude 2.1.4",
   * "Paused · not taking new jobs · Windows 11", "Offline · last seen 2 h ago".
   */
  readonly status: string;
  /** `warning` tones the status line, as for an incompatible version. */
  readonly statusTone?: 'warning';
  /** The running job, linked after the status line. */
  readonly job?: { readonly id: string; readonly title: string; readonly href?: string };
  readonly busy: number;
  /** Null when the computer does not report its slot count. */
  readonly slots: number | null;
  /** CPU percent; null when there is no sample. */
  readonly cpu: number | null;
  /** Round trip in ms; null when offline or for this computer. */
  readonly latencyMs: number | null;
}

/**
 * The factory's computers (Magic Patterns ComputerRow table, L2-039): Computer (status dot,
 * mono name, "this computer", a status line), Slots, CPU and Latency. Online rows select on
 * click, Enter or Space (choose again to clear); offline rows cannot be selected. The running
 * job links to its detail through `jobOpen`. CPU hides under 768 px (L2-055 AC5).
 */
@Component({
  selector: 'tutti-computers-table',
  templateUrl: './computers-table.html',
  styleUrl: './computers-table.scss',
  imports: [StatusDot, Slots, Meter, Latency],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ComputersTable {
  readonly computers = input.required<readonly ComputerRow[]>();
  /** Names the table, as "Computers in Studio"; visually hidden. */
  readonly caption = input.required<string>();
  /** The selected computer's name; shared with the network ring. */
  readonly selected = model<string | null>(null);
  /** The running job's link was followed: open the job with this id. */
  readonly jobOpen = output<string>();

  protected toggle(row: ComputerRow): void {
    if (row.state === 'offline') return;
    this.selected.set(this.selected() === row.name ? null : row.name);
  }

  protected onKey(event: KeyboardEvent, row: ComputerRow): void {
    if (event.target !== event.currentTarget) return;
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.toggle(row);
    }
  }

  protected open(event: MouseEvent, id: string, href?: string): void {
    event.stopPropagation();
    if (!href) event.preventDefault();
    this.jobOpen.emit(id);
  }
}
