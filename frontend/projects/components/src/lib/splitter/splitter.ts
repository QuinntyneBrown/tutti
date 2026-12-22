import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';

@Component({
  selector: 'tutti-splitter',
  templateUrl: './splitter.html',
  styleUrl: './splitter.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'separator',
    tabindex: '0',
    'aria-orientation': 'vertical',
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
    '(keydown)': 'key($event)',
  },
})
export class Splitter {
  readonly label = input('Resize objects');
  readonly size = model(280);
  readonly min = input(160);
  readonly max = input(480);
  protected readonly value = computed(() => this.clamp(this.size()));
  private drag?: { id: number; x: number; width: number };

  private clamp(width: number) {
    return Math.max(this.min(), Math.min(this.max(), width));
  }

  protected start(event: PointerEvent) {
    if (this.drag || event.button !== 0) return;
    const handle = event.currentTarget as HTMLElement;
    handle.focus();
    handle.setPointerCapture(event.pointerId);
    this.drag = { id: event.pointerId, x: event.clientX, width: this.value() };
  }
  protected move(event: PointerEvent) {
    if (this.drag && this.drag.id === event.pointerId)
      this.size.set(this.clamp(this.drag.width + event.clientX - this.drag.x));
  }
  protected stop(event: PointerEvent) {
    if (this.drag?.id === event.pointerId) this.drag = undefined;
  }
  protected key(event: KeyboardEvent) {
    const targets = new Map([
      ['ArrowLeft', this.value() - 8],
      ['ArrowRight', this.value() + 8],
      ['Home', this.min()],
      ['End', this.max()],
    ]);
    const width = targets.get(event.key);
    if (width === undefined) return;
    event.preventDefault();
    this.size.set(this.clamp(width));
  }
}
