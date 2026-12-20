import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import type { ComputerState } from '../status-dot/status-dot';

/** One computer on the ring. The first is drawn on top; put this computer first. */
export interface RingComputer {
  readonly name: string;
  readonly state: ComputerState;
  readonly self?: boolean;
  /** Slots running a job, and slots in all: "running 1 of 2"; null slots when not reported ("running 1"). */
  readonly busy: number;
  readonly slots: number | null;
  /** When an offline computer was last seen, as "2 h ago". */
  readonly lastSeen?: string;
}

/** A job queued on `from` is running on `to` (computer names). */
export interface RingLink {
  readonly from: string;
  readonly to: string;
}

/** `no`: peers are here. `searching`: no peer has answered yet. `isolated`: no network. */
export type RingAlone = 'no' | 'searching' | 'isolated';

const CENTRE = { x: 220, y: 150 };
const RADIUS = 100;
/** Five seats on the ring, as in the Tutti mark; the first at the top. */
const SEATS = 5;
const ANGLES = Array.from({ length: SEATS }, (_, k) => ((-90 + k * 72) * Math.PI) / 180);
const round = (n: number) => Math.round(n * 10) / 10;
const POSITIONS = ANGLES.map((a) => ({
  x: round(CENTRE.x + RADIUS * Math.cos(a)),
  y: round(CENTRE.y + RADIUS * Math.sin(a)),
}));

/** Where a node's name and status sit: outside the ring, beside the node. */
function labelAt(i: number): { x: number; y: number; anchor: 'start' | 'end' } {
  const a = ANGLES[i];
  const cos = Math.cos(a);
  const sin = Math.sin(a);
  if (sin < -0.9) return { x: CENTRE.x + 30, y: POSITIONS[i].y - 4, anchor: 'start' };
  return {
    x: round(CENTRE.x + (RADIUS + 24) * cos),
    y: round(CENTRE.y + (RADIUS + 20) * sin + (sin > 0.5 ? 8 : -4)),
    anchor: cos > 0 ? 'start' : 'end',
  };
}

/**
 * The Tutti mark made live (Magic Patterns NetworkRing): each computer is a node on one ring
 * around the number of jobs running, this computer on top with a hollow centre. A Signal chord
 * with a travelling dot joins a computer to the peer running a job it queued. Online nodes are
 * toggle buttons (Enter or Space) that select the computer; offline nodes are not focusable.
 * While alone the ring is quiet, the other seats are dashed and this computer sends a beacon.
 * The ring has five seats; computers past the fifth are not drawn.
 */
@Component({
  selector: 'tutti-network-ring',
  templateUrl: './network-ring.html',
  styleUrl: './network-ring.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NetworkRing {
  readonly computers = input.required<readonly RingComputer[]>();
  readonly links = input<readonly RingLink[]>([]);
  /** Jobs running in the factory. */
  readonly running = input(0);
  /** The factory's name: the ring is "Computers in <factory>". */
  readonly factory = input.required<string>();
  /** The multicast group, shown while looking for peers. */
  readonly multicast = input('');
  readonly alone = input<RingAlone>('no');
  /** The selected computer's name; shared with the computers table. */
  readonly selected = model<string | null>(null);

  protected readonly centre = CENTRE;
  protected readonly radius = RADIUS;
  protected readonly quiet = computed(() => this.alone() !== 'no');
  protected readonly seats = POSITIONS.slice(1);

  protected readonly nodes = computed(() =>
    this.computers()
      .slice(0, SEATS)
      .map((c, i) => {
        const sub =
          c.state === 'offline'
            ? `offline · ${c.lastSeen ?? 'just now'}`
            : c.state === 'running'
              ? c.slots === null
                ? `running ${c.busy}`
                : `running ${c.busy} of ${c.slots}`
              : c.state;
        return {
          computer: c,
          at: POSITIONS[i],
          label: labelAt(i),
          online: c.state !== 'offline',
          sub: c.self ? `this computer · ${sub}` : sub,
          // The visible name and status, in order, so the accessible name contains the label (WCAG 2.5.3).
          name: `${c.name}, ${c.self ? `this computer · ${sub}` : sub}`,
        };
      }),
  );

  protected readonly chords = computed(() => {
    const seat = new Map(this.computers().slice(0, SEATS).map((c, i) => [c.name, POSITIONS[i]]));
    const seen = new Set<string>();
    return this.links().flatMap((link) => {
      const key = `${link.from}>${link.to}`;
      const a = seat.get(link.from);
      const b = seat.get(link.to);
      if (!a || !b || link.from === link.to || seen.has(key)) return [];
      seen.add(key);
      return [{ key, a, b, dx: `${round(b.x - a.x)}px`, dy: `${round(b.y - a.y)}px` }];
    });
  });

  protected toggle(name: string, online: boolean): void {
    if (!online) return;
    this.selected.set(this.selected() === name ? null : name);
  }

  protected onKey(event: KeyboardEvent, name: string, online: boolean): void {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.toggle(name, online);
    }
  }
}
