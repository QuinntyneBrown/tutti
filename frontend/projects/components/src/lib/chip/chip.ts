import { ChangeDetectionStrategy, Component, booleanAttribute, input, model } from '@angular/core';

/**
 * A small toggleable label on a native <button aria-pressed>: 28px, 6px radius,
 * an inset 1px line; pressed gets the raised ground and a stronger line.
 * `<button tutti-chip [(pressed)]="mine">Mine</button>`
 */
@Component({
  selector: 'button[tutti-chip]',
  templateUrl: './chip.html',
  styleUrl: './chip.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'chip',
    type: 'button',
    '[attr.aria-pressed]': 'pressed() ? "true" : "false"',
    '[disabled]': 'disabled()',
    '(click)': 'toggle()',
  },
})
export class Chip {
  readonly pressed = model(false);
  readonly disabled = input(false, { transform: booleanAttribute });

  protected toggle(): void {
    this.pressed.update((pressed) => !pressed);
  }
}
