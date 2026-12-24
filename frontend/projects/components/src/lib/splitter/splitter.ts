import { ChangeDetectionStrategy, Component, computed, input, model, output, signal } from '@angular/core';

/**
 * A focusable separator that resizes the pane before it: left of a `vertical` one, above a
 * `horizontal` one. `grip` is a wide handle between panes; `line` is a 1px divider with a wider
 * grab area (L2-268).
 */
@Component({
  selector: 'tutti-splitter',
  templateUrl: './splitter.html',
  styleUrl: './splitter.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'splitter',
    role: 'separator',
    tabindex: '0',
    '[class.splitter--line]': 'variant() === "line"',
    '[class.splitter--vertical]': 'orientation() === "vertical"',
    '[class.splitter--horizontal]': 'orientation() === "horizontal"',
    '[class.splitter--dragging]': 'dragging()',
    '[attr.aria-orientation]': 'orientation()',
    '[attr.aria-label]': 'label()',
    '[attr.aria-valuemin]': 'min()',
    '[attr.aria-valuemax]': 'max()',
    '[attr.aria-valuenow]': 'value()',
    '[attr.aria-valuetext]': 'value() + " pixels"',
    '(pointerdown)': 'start($event)',
    '(pointermove)': 'move($event)',
    '(pointerup)': 'stop($event)',
    '(pointercancel)': 'stop($event)',
    '(lostpointercapture)': 'stop($event)',
    '(dblclick)': 'restore.emit()',
    '(keydown)': 'key($event)',
  },
})
export class Splitter {
  readonly label = input('Resize objects');
  readonly orientation = input<'vertical' | 'horizontal'>('vertical');
  readonly variant = input<'grip' | 'line'>('grip');
  readonly size = model(280);
  readonly min = input(160);
  readonly max = input(480);
  /** A double-click: the owner puts its default size back. */
  readonly restore = output<void>();
  protected readonly value = computed(() => this.clamp(this.size()));
  protected readonly dragging = signal(false);
  private drag?: { id: number; from: number; size: number };

  private clamp(size: number) {
    return Math.max(this.min(), Math.min(this.max(), size));
  }

  private at(event: PointerEvent) {
    return this.orientation() === 'vertical' ? event.clientX : event.clientY;
  }

  private resize(size: number) {
    const next = this.clamp(size);
    if (next !== this.value()) this.size.set(next);
  }

  protected start(event: PointerEvent) {
    if (this.drag || event.button !== 0) return;
    // No text selection while the pointer is down.
    event.preventDefault();
    const handle = event.currentTarget as HTMLElement;
    handle.focus();
    handle.setPointerCapture(event.pointerId);
    this.drag = { id: event.pointerId, from: this.at(event), size: this.value() };
    this.dragging.set(true);
  }
  protected move(event: PointerEvent) {
    if (this.drag?.id === event.pointerId) this.resize(this.drag.size + this.at(event) - this.drag.from);
  }
  protected stop(event: PointerEvent) {
    if (this.drag?.id !== event.pointerId) return;
    this.drag = undefined;
    this.dragging.set(false);
  }
  protected key(event: KeyboardEvent) {
    const [back, forward] =
      this.orientation() === 'vertical' ? ['ArrowLeft', 'ArrowRight'] : ['ArrowUp', 'ArrowDown'];
    const targets = new Map([
      [back, this.value() - 8],
      [forward, this.value() + 8],
      ['Home', this.min()],
      ['End', this.max()],
    ]);
    const size = targets.get(event.key);
    if (size === undefined) return;
    event.preventDefault();
    this.resize(size);
  }
}
