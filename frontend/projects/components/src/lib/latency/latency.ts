import { ChangeDetectionStrategy, Component, booleanAttribute, computed, input } from '@angular/core';

/**
 * A computer's round trip (Magic Patterns Latency): three rising bars lit by speed (under 5 ms
 * three, under 10 ms two, otherwise one) and the whole milliseconds. This computer reads
 * "local"; no value (offline) reads an em dash.
 */
@Component({
  selector: 'tutti-latency',
  templateUrl: './latency.html',
  styleUrl: './latency.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'latency' },
})
export class Latency {
  readonly ms = input.required<number | null>();
  /** This computer: no round trip to measure. */
  readonly local = input(false, { transform: booleanAttribute });

  protected readonly bars = computed(() => {
    const ms = this.ms() ?? Infinity;
    const lit = ms < 5 ? 3 : ms < 10 ? 2 : 1;
    return [1, 2, 3].map((bar) => bar <= lit);
  });
}
