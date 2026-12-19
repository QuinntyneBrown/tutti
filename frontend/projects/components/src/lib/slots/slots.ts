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
    '[attr.aria-label]': 'used() + " of " + total() + " slots busy"',
  },
})
export class Slots {
  readonly used = input.required<number>();
  /** Slots on the computer, 1–8. */
  readonly total = input.required<number>();

  protected readonly cells = computed(() =>
    Array.from({ length: this.total() }, (_, i) => i < this.used()),
  );
}
