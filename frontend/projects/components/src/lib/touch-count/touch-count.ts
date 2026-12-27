import { ChangeDetectionStrategy, Component, booleanAttribute, input } from '@angular/core';

/** A number to read at a glance and tap for what it counts (MP Tablet mode): `<a tutti-touch-count>`. */
@Component({
  selector: 'a[tutti-touch-count]',
  templateUrl: './touch-count.html',
  styleUrl: './touch-count.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'touch-count', '[class.touch-count--bad]': 'bad() && value() > 0' },
})
export class TouchCount {
  readonly value = input.required<number>();
  readonly label = input.required<string>();
  /** Coloured as a failure when it is more than zero. */
  readonly bad = input(false, { transform: booleanAttribute });
}
