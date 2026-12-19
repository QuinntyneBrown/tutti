import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type ProgressTone = 'default' | 'success';

/**
 * A 6px bar on the raised ground with a Signal fill. Without a value it is
 * indeterminate and slides. `<tutti-progress label="3 of 5 tasks" [value]="3" [max]="5" />`
 */
@Component({
  selector: 'tutti-progress',
  templateUrl: './progress.html',
  styleUrl: './progress.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    role: 'progressbar',
    '[class]': 'classes()',
    '[attr.aria-label]': 'label()',
    '[attr.aria-valuenow]': 'value()',
    '[attr.aria-valuemin]': 'determinate() ? 0 : null',
    '[attr.aria-valuemax]': 'determinate() ? max() : null',
  },
})
export class Progress {
  readonly label = input.required<string>();
  /** Work done, from 0 to max; leave unset while the amount is unknown. */
  readonly value = input<number | null>(null);
  readonly max = input(100);
  readonly tone = input<ProgressTone>('default');

  protected readonly determinate = computed(() => this.value() !== null);

  /** The bar's width, kept inside the track. */
  protected readonly width = computed(() => {
    const value = this.value();
    if (value === null || this.max() <= 0) {
      return null;
    }
    const share = Math.min(Math.max(value / this.max(), 0), 1);
    return `${Math.round(share * 1000) / 10}%`;
  });

  protected readonly classes = computed(() => {
    let classes = 'progress';
    if (!this.determinate()) classes += ' progress--indeterminate';
    if (this.tone() === 'success') classes += ' progress--success';
    return classes;
  });
}
