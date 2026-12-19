import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Above this percentage the fill turns Signal. */
const HOT = 85;

/**
 * CPU as a thin bar and a mono percentage (Magic Patterns Meter): a `meter` from 0 to 100
 * named by `label`. With no value (an offline computer) it shows an em dash.
 */
@Component({
  selector: 'tutti-meter',
  templateUrl: './meter.html',
  styleUrl: './meter.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'value() === null ? "meter__none" : "meter"',
    '[attr.role]': 'value() === null ? null : "meter"',
    '[attr.aria-label]': 'value() === null ? null : label()',
    '[attr.aria-valuenow]': 'value()',
    '[attr.aria-valuemin]': 'value() === null ? null : 0',
    '[attr.aria-valuemax]': 'value() === null ? null : 100',
  },
})
export class Meter {
  /** Whole percent, or null when there is no sample. */
  readonly value = input.required<number | null>();
  /** Names the computer, as "Kofi's ThinkPad CPU". */
  readonly label = input.required<string>();

  protected readonly hot = computed(() => (this.value() ?? 0) > HOT);
}
