import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Job slots in use (Magic Patterns Slots): one pip per slot, filled when busy, then used/total
 * in mono. Read as "1 of 2 slots busy"; pips and count are hidden from assistive tech.
 */
@Component({
  selector: 'tutti-slots',
  templateUrl: './slots.html',
  styleUrl: './slots.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'slots',
    role: 'img',
    '[attr.aria-label]': 'label()',
  },
})
export class Slots {
  readonly used = input.required<number>();
  /** Slots on the computer, 1–8; null when the computer does not report it (an em dash, no pips). */
  readonly total = input.required<number | null>();

  protected readonly cells = computed(() =>
    Array.from({ length: this.total() ?? 0 }, (_, i) => i < this.used()),
  );
  protected readonly label = computed(() => {
    const total = this.total();
    if (total !== null) return `${this.used()} of ${total} slots busy`;
    return `${this.used()} ${this.used() === 1 ? 'slot' : 'slots'} busy`;
  });
}
