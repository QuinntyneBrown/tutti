import { NgComponentOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  Type,
  afterNextRender,
  inject,
  Injector,
  computed,
  input,
  linkedSignal,
  output,
} from '@angular/core';
import { Button } from '../button/button';
import type { BrowseObject, ObjectView } from '../object-browser/object-browser';

export interface DashboardFrame {
  readonly id: string;
  readonly object: BrowseObject;
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
  readonly accent?: boolean;
}

function clamp(value: number, min: number, max: number) {
  return Number.isFinite(value) ? Math.max(min, Math.min(max, Math.round(value))) : min;
}

function normalize(frame: DashboardFrame): DashboardFrame {
  const width = clamp(frame.width, 3, 12);
  const height = clamp(frame.height, 3, 12);
  return {
    ...frame,
    width,
    height,
    x: clamp(frame.x, 0, 12 - width),
    y: clamp(frame.y, 0, 12 - height),
  };
}

@Component({
  selector: 'tutti-dashboard-canvas',
  imports: [Button, NgComponentOutlet],
  templateUrl: './dashboard-canvas.html',
  styleUrl: './dashboard-canvas.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardCanvas {
  readonly layout = input.required<readonly DashboardFrame[]>();
  readonly views = input.required<ReadonlyMap<string, Type<ObjectView>>>();
  readonly selected = output<string | null>();
  readonly commit = output<readonly DashboardFrame[]>();
  readonly cancelled = output<void>();

  private readonly injector = inject(Injector);
  private readonly original = computed(() => this.layout().map(normalize));
  protected readonly draft = linkedSignal(() => this.original());
  protected readonly selection = linkedSignal<DashboardFrame[], string | null>({
    source: this.original,
    computation: () => null,
  });
  protected readonly current = computed(() => this.draft().find((f) => f.id === this.selection()));
  protected readonly dirty = computed(() =>
    this.draft().some((f, i) => {
      const saved = this.original()[i];
      return (
        f.x !== saved.x || f.y !== saved.y || f.width !== saved.width || f.height !== saved.height
      );
    }),
  );

  protected select(id: string | null) {
    if (this.selection() !== id) {
      this.selection.set(id);
      this.selected.emit(id);
    }
  }

  protected key(event: KeyboardEvent, frame: DashboardFrame, resize: boolean) {
    const dx = Number(event.key === 'ArrowRight') - Number(event.key === 'ArrowLeft');
    const dy = Number(event.key === 'ArrowDown') - Number(event.key === 'ArrowUp');
    if (!dx && !dy) return;
    event.preventDefault();
    this.select(frame.id);
    // Key repeats can arrive before Angular refreshes the template context.
    const latest = this.current();
    if (!latest) return;
    this.edit(latest, resize, dx, dy);
    const handle = event.currentTarget as HTMLElement;
    afterNextRender(
      () => {
        if (handle.matches(':focus'))
          handle.scrollIntoView?.({ block: 'nearest', inline: 'nearest' });
      },
      { injector: this.injector },
    );
  }

  private edit(frame: DashboardFrame, resize: boolean, dx: number, dy: number) {
    const next = resize
      ? {
          ...frame,
          width: clamp(frame.width + dx, 3, 12 - frame.x),
          height: clamp(frame.height + dy, 3, 12 - frame.y),
        }
      : normalize({ ...frame, x: frame.x + dx, y: frame.y + dy });
    this.draft.update((items) => items.map((item) => (item.id === frame.id ? next : item)));
  }

  private drag?: {
    pointer: number;
    layout: readonly DashboardFrame[];
    frame: DashboardFrame;
    resize: boolean;
    startX: number;
    startY: number;
    cellWidth: number;
    cellHeight: number;
  };

  protected begin(event: PointerEvent, frame: DashboardFrame, resize: boolean, grid: HTMLElement) {
    if (event.button !== 0 || this.drag?.layout === this.layout()) return;
    const bounds = grid.getBoundingClientRect();
    if (!bounds.width || !bounds.height) return;
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    this.select(frame.id);
    this.drag = {
      pointer: event.pointerId,
      layout: this.layout(),
      frame,
      resize,
      startX: event.clientX,
      startY: event.clientY,
      cellWidth: bounds.width / 12,
      cellHeight: bounds.height / 12,
    };
  }

  protected update(event: PointerEvent) {
    const drag = this.drag;
    if (!drag || drag.pointer !== event.pointerId || drag.layout !== this.layout()) return;
    const dx = Math.round((event.clientX - drag.startX) / drag.cellWidth);
    const dy = Math.round((event.clientY - drag.startY) / drag.cellHeight);
    this.edit(drag.frame, drag.resize, dx, dy);
  }

  protected finish(event: PointerEvent) {
    const drag = this.drag;
    if (!drag || drag.pointer !== event.pointerId) return;
    if (event.type === 'pointerup') this.update(event);
    else if (drag.layout === this.layout()) this.edit(drag.frame, drag.resize, 0, 0);
    this.drag = undefined;
  }

  protected save() {
    this.commit.emit(this.draft().map((f) => ({ ...f, object: { ...f.object } })));
  }

  protected cancel() {
    this.drag = undefined;
    this.draft.set(this.original());
    this.cancelled.emit();
  }
}
