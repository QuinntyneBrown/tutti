import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Icon } from '../icon/icon';

interface Hop {
  readonly id: number;
  readonly from: number;
  readonly to: number;
}

interface LogLine {
  readonly id: number;
  readonly t: number;
  readonly text: string;
}

const C = 200;
const R = 140;

const BASE = ['ada-macbook', 'kofi-thinkpad', 'mira-mini', 'sami-pc', 'lena-air'];
const EXTRA = ['your-laptop', 'spare-imac', 'qa-mini'];
const MAX = BASE.length + EXTRA.length;

const JOBS = [
  { kind: 'implement', title: 'CSV invoice export endpoint' },
  { kind: 'test', title: 'LedgerSyncTests.Retry' },
  { kind: 'review', title: 'PR #214 currency rounding' },
  { kind: 'design', title: 'dark mode for settings' },
  { kind: 'spec', title: 'audit log export to S3' },
];

function degrees(i: number, n: number): number {
  return -90 + (i * 360) / n;
}

function pos(i: number, n: number, r: number): { x: number; y: number } {
  const a = (degrees(i, n) * Math.PI) / 180;
  return { x: C + r * Math.cos(a), y: C + r * Math.sin(a) };
}

function stamp(t: number): string {
  const s = 14 * 3600 + 20 * 60 + t;
  const two = (v: number) => String(v).padStart(2, '0');
  return `${two(Math.floor(s / 3600))}:${two(Math.floor((s % 3600) / 60))}:${two(s % 60)}`;
}

/**
 * The marketing hero (MP Tutti Site, Landing: HeroRing). Computers on one Wi-Fi
 * find each other one at a time and, once all are in, the ring closes into the
 * Tutti mark; then jobs travel round it to whichever computer is free. Visitors
 * can add their own laptop and replay. Under reduced motion the finished
 * factory shows at once and nothing moves.
 */
@Component({
  selector: 'tutti-hero-ring',
  templateUrl: './hero-ring.html',
  styleUrl: './hero-ring.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'hero-ring' },
})
export class HeroRing {
  private readonly window = inject(DOCUMENT).defaultView;

  /** The factory's name, shown in the log header. */
  readonly factory = input('Studio');
  /** The multicast group the computers announce on. */
  readonly multicast = input('239.42.0.7:5310');

  protected readonly centre = C;
  protected readonly radius = R;
  protected readonly maxComputers = MAX;
  protected readonly baseCount = BASE.length;

  protected readonly reduce =
    this.window?.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;

  protected readonly total = signal(BASE.length);
  protected readonly joined = signal(this.reduce ? BASE.length : 1);
  protected readonly formed = signal(this.reduce);
  protected readonly handshake = signal<{ id: number; index: number } | null>(null);
  protected readonly hop = signal<Hop | null>(null);
  protected readonly busy = signal<readonly number[]>([]);
  protected readonly log = signal<readonly LogLine[]>([]);

  /** Bumped by replay, so the join sequence restarts even when the count is unchanged. */
  private readonly run = signal(0);
  private clock = 0;
  private seq = 0;
  private timers: ReturnType<typeof setTimeout>[] = [];

  protected readonly computers = computed(() => {
    const total = this.total();
    const names = [...BASE, ...EXTRA].slice(0, total);
    return names.slice(0, this.joined()).map((name, i) => {
      const p = pos(i, total, R);
      const out = pos(i, total, R + 46);
      const a = (degrees(i, total) * Math.PI) / 180;
      const cos = Math.cos(a);
      const sin = Math.sin(a);
      return {
        name,
        self: i === 0,
        busy: this.busy().includes(i),
        transform: `translate(${p.x}px, ${p.y}px)`,
        from: `translate(${out.x}px, ${out.y}px)`,
        labelX: cos * 44,
        labelY: sin * 44 + (sin > 0.6 ? 12 : sin < -0.6 ? -4 : 5),
        anchor: cos > 0.35 ? 'start' : cos < -0.35 ? 'end' : 'middle',
      };
    });
  });

  protected readonly self = computed(() => pos(0, this.total(), R));
  protected readonly announcing = computed(() => !this.reduce && this.joined() < this.total());
  protected readonly handshakePath = computed(() => {
    const h = this.handshake();
    if (!h || h.index >= this.total()) return null;
    const a = pos(h.index, this.total(), R);
    const b = this.self();
    return { id: h.id, d: `M ${a.x} ${a.y} L ${b.x} ${b.y}` };
  });
  protected readonly ariaLabel = computed(
    () => `${this.joined()} of ${this.total()} computers joined in one ring`,
  );
  protected readonly addLabel = computed(() => {
    const total = this.total();
    if (total === BASE.length) return 'Add your laptop';
    return total >= MAX ? 'Room is full' : 'Add another';
  });
  protected readonly canAdd = computed(() => this.total() < MAX && this.joined() >= this.total());
  protected readonly lines = computed(() => this.log().map((l) => ({ ...l, time: stamp(l.t) })));

  /** The job's position round the ring, as a rotation about the centre. */
  protected readonly hopRotation = signal<number | null>(null);

  constructor() {
    this.log.set([this.startLine()]);
    inject(DestroyRef).onDestroy(() => this.stop());

    // Peers answer one at a time; once all are in the ring closes.
    effect((onCleanup) => {
      this.run();
      const joined = this.joined();
      const total = this.total();
      if (this.reduce || joined >= total) return;
      const first = joined === 1 && !untracked(this.formed);
      const timer = setTimeout(() => this.answer(joined), first ? 1500 : 1000);
      onCleanup(() => clearTimeout(timer));
    });

    // Once the ring is closed, jobs flow to whichever computer is free.
    effect((onCleanup) => {
      const ready = this.formed() && this.joined() >= this.total();
      if (this.reduce || !ready) return;
      const flow = setInterval(() => untracked(() => this.claim()), 1800);
      onCleanup(() => clearInterval(flow));
    });
  }

  protected add(): void {
    if (!this.canAdd()) return;
    this.total.update((t) => Math.min(t + 1, MAX));
    if (this.reduce) this.joined.set(this.total());
  }

  protected replay(): void {
    this.stop();
    this.clock = 0;
    this.joined.set(this.reduce ? this.total() : 1);
    this.formed.set(this.reduce);
    this.hop.set(null);
    this.hopRotation.set(null);
    this.handshake.set(null);
    this.busy.set([]);
    this.log.set([this.startLine()]);
    this.run.update((r) => r + 1);
  }

  private answer(index: number): void {
    const total = this.total();
    const name = [...BASE, ...EXTRA][index];
    this.seq += 1;
    this.handshake.set({ id: this.seq, index });
    this.say(`${name} answered · handshake ${2 + ((index * 7) % 9)} ms`);
    this.joined.set(index + 1);
    if (index + 1 === total && !this.formed()) {
      this.later(() => {
        this.formed.set(true);
        this.say(`ring closed · ${total} computers in ${this.factory()}`, 0);
      }, 450);
    }
  }

  private claim(): void {
    const total = this.total();
    const from = Math.floor(Math.random() * total);
    let to = Math.floor(Math.random() * (total - 1));
    if (to >= from) to += 1;
    const job = JOBS[this.seq % JOBS.length];
    this.seq += 1;
    this.hop.set({ id: this.seq, from, to });
    // Start at the sender, then turn the short way round to the claimer.
    const start = degrees(from, total);
    let delta = degrees(to, total) - start;
    if (delta > 180) delta -= 360;
    if (delta < -180) delta += 360;
    this.hopRotation.set(start);
    this.later(() => this.hopRotation.set(start + delta), 20);
    this.busy.update((b) => [...b.filter((x) => x !== to), to].slice(-2));
    this.say(`${[...BASE, ...EXTRA][to]} claimed ${job.kind} · ${job.title}`, 2);
  }

  private say(text: string, gap = 1): void {
    this.clock += gap;
    this.seq += 1;
    const line = { id: this.seq, t: this.clock, text };
    this.log.update((l) => [...l, line].slice(-4));
  }

  private startLine(): LogLine {
    return { id: 0, t: 0, text: `announcing on ${this.multicast()} · looking for peers` };
  }

  private later(fn: () => void, ms: number): void {
    this.timers.push(setTimeout(fn, ms));
  }

  private stop(): void {
    this.timers.forEach(clearTimeout);
    this.timers = [];
  }
}
