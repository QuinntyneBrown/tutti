import { lifecycle } from '@tutti/components';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { Icon } from '@tutti/components';
import { modelTierLabel } from '../../core/model-tiers';
import { duration } from '../interval';
import {
  CARD_HEIGHT,
  CARD_WIDTH,
  cardType,
  type WorkflowCard,
  type WorkflowCardType,
  type WorkflowRun,
} from '../workflow';

interface Point {
  x: number;
  y: number;
}

/** The two ports stay on the horizontal midline as a card moves. */
function path(from: WorkflowCard, end: Point): string {
  const x = from.x + CARD_WIDTH;
  const y = from.y + CARD_HEIGHT / 2;
  const bend = Math.max(48, Math.abs(end.x - x) * 0.45);
  if (end.x <= x + 24) {
    // A return path must go around the faces even when both cards are on the same row.
    const via =
      Math.abs(end.y - y) > CARD_HEIGHT + 24
        ? (end.y + y) / 2
        : Math.max(end.y, y) + CARD_HEIGHT / 2 + 24;
    return `M${x} ${y} C${x + 44} ${y} ${x + 44} ${via} ${x} ${via} H${end.x} C${end.x - 44} ${via} ${end.x - 44} ${end.y} ${end.x} ${end.y}`;
  }
  return `M${x} ${y} C${x + bend} ${y} ${end.x - bend} ${end.y} ${end.x} ${end.y}`;
}

@Component({
  selector: 'app-workflow-canvas',
  imports: [Icon],
  templateUrl: './workflow-canvas.html',
  styleUrl: './workflow-canvas.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'workflow-canvas',
    '(keydown.escape)': 'escape($event)',
    '(dragover)': 'dragOver($event)',
    '(drop)': 'drop($event)',
  },
})
export class WorkflowCanvas {
  protected readonly lifecycle = lifecycle;
  readonly cards = input.required<WorkflowCard[]>();
  readonly selected = input.required<number>();
  readonly run = input<WorkflowRun>();
  readonly busy = input(false);
  readonly pick = output<number>();
  readonly move = output<Point & { id: number }>();
  readonly link = output<{ from: number; to: number }>();
  readonly add = output<Point & { type: WorkflowCardType }>();
  protected readonly cardType = cardType;
  protected readonly duration = duration;
  protected readonly modelTierLabel = modelTierLabel;
  readonly from = signal(0);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly preview = signal<{ id: number; point: Point } | null>(null);
  private gesture?: { card: WorkflowCard; start: Point; port: boolean };
  private dragged = false;

  protected readonly status = computed(() => {
    const run = this.run();
    const states = new Map<number, string>(run?.jobs.map((job) => [job.cardId, job.status]));
    for (const pause of run?.pauses ?? []) states.set(pause.cardId, pause.status);
    for (const sub of run?.subRuns ?? []) states.set(sub.cardId, sub.status);
    return states;
  });
  protected readonly width = computed(() =>
    Math.max(0, ...this.cards().map((c) => c.x + CARD_WIDTH + 40)),
  );
  protected readonly height = computed(() =>
    Math.max(0, ...this.cards().map((c) => c.y + CARD_HEIGHT + 40)),
  );
  protected readonly edges = computed(() => {
    const map = new Map(this.cards().map((c) => [c.id, c]));
    return this.cards().flatMap((card) =>
      card.after.map((id) => {
        const end = { x: card.x - 6, y: card.y + CARD_HEIGHT / 2 };
        return {
          id: id + '-' + card.id,
          line: path(map.get(id)!, end),
          arrow: `M${end.x - 8} ${end.y - 5}l9 5-9 5Z`,
        };
      }),
    );
  });
  protected readonly draftPath = computed(() => {
    const drag = this.preview();
    return drag
      ? path(
          this.cards().find((c) => c.id === drag.id)!,
          drag.point,
        )
      : '';
  });

  constructor() {
    // The graph also changes size when the editor moves below it or fields expand.
    // Measure the actual canvas, including its first layout, after those changes.
    const observer = new ResizeObserver(() => this.scrollToCard(this.selected()));
    observer.observe(this.host.nativeElement);
    inject(DestroyRef).onDestroy(() => observer.disconnect());
  }

  reveal(id: number): void {
    afterNextRender(() => this.scrollToCard(id), { injector: this.injector });
  }

  private scrollToCard(id: number): void {
    const host = this.host.nativeElement;
    const card = this.cards().find((c) => c.id === id);
    if (!card) return;
    const offset = (pos: number, size: number, scroll: number, span: number) =>
      pos < scroll + 20 || pos + size > scroll + span - 20 ? pos + (size - span) / 2 : scroll;
    host.scrollLeft = offset(card.x, CARD_WIDTH, host.scrollLeft, host.clientWidth);
    host.scrollTop = offset(card.y, CARD_HEIGHT, host.scrollTop, host.clientHeight);
  }

  /** Uses up Escape only when there is something to cancel (L2-292 AC4). */
  protected escape(event: Event): void {
    if (!this.from() && !this.gesture) return;
    event.preventDefault();
    this.cancel();
  }

  cancel(): void {
    this.gesture = undefined;
    this.from.set(0);
    this.preview.set(null);
  }

  private point(e: MouseEvent): Point {
    const host = this.host.nativeElement;
    const rect = host.getBoundingClientRect();
    return {
      x: Math.round(e.clientX - rect.left + host.scrollLeft),
      y: Math.round(e.clientY - rect.top + host.scrollTop),
    };
  }

  protected start(e: PointerEvent, card: WorkflowCard, port: boolean): void {
    this.dragged = false;
    if (this.busy() || this.run() || e.button !== 0 || !e.isPrimary || (!port && this.from()))
      return;
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
    this.gesture = { card, port, start: this.point(e) };
  }

  protected drag(e: PointerEvent): void {
    if (!this.gesture || !e.isPrimary) return;
    const { card, port, start } = this.gesture;
    const point = this.point(e);
    const dx = point.x - start.x,
      dy = point.y - start.y;
    if (!this.dragged && Math.hypot(dx, dy) < 4) return;
    this.dragged = true;
    if (port) {
      this.preview.set({ id: card.id, point });
    } else {
      this.pick.emit(card.id);
      this.move.emit({ id: card.id, x: card.x + dx, y: card.y + dy });
    }
  }

  protected end(e: PointerEvent): void {
    const drag = this.gesture;
    if (!drag || !e.isPrimary) return;
    this.gesture = undefined;
    this.preview.set(null);
    if (this.dragged && drag.port) {
      const target = document
        .elementFromPoint(e.clientX, e.clientY)
        ?.closest<HTMLElement>('[data-card]');
      this.from.set(0);
      if (target) this.link.emit({ from: drag.card.id, to: Number(target.dataset['card']) });
    }
  }

  protected choose(event: MouseEvent, id: number, port: boolean): void {
    if (event.detail && this.dragged) return;
    if (port) this.from.set(this.from() === id ? 0 : id);
    else if (this.from()) {
      this.link.emit({ from: this.from(), to: id });
      this.from.set(0);
    } else this.pick.emit(id);
  }

  protected nudge(event: KeyboardEvent, card: WorkflowCard): void {
    if (this.busy() || this.run()) return;
    const arrows: Record<string, number[]> = {
      ArrowLeft: [-1, 0],
      ArrowRight: [1, 0],
      ArrowDown: [0, 1],
      ArrowUp: [0, -1],
    };
    const direction = arrows[event.key];
    if (!direction) return;
    event.preventDefault();
    this.pick.emit(card.id);
    this.move.emit({ id: card.id, x: card.x + direction[0] * 20, y: card.y + direction[1] * 20 });
    this.reveal(card.id);
  }

  protected dragOver(e: DragEvent): void {
    if (!this.run() && !this.busy() && e.dataTransfer?.types.includes('application/x-tutti-job'))
      e.preventDefault();
  }

  protected drop(e: DragEvent): void {
    if (this.run() || this.busy() || !e.dataTransfer?.types.includes('application/x-tutti-job'))
      return;
    e.preventDefault();
    const point = this.point(e);
    const type = e.dataTransfer.getData('application/x-tutti-job');
    if (type !== 'loop' && type !== 'job' && type !== 'pause' && type !== 'workflow') return;
    this.add.emit({
      x: point.x - CARD_WIDTH / 2,
      y: point.y - CARD_HEIGHT / 2,
      type,
    });
  }
}
