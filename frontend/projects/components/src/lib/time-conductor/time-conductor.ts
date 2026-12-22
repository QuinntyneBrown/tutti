import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  linkedSignal,
  model,
} from '@angular/core';
import { Button } from '../button/button';
import { FormField } from '../form-field/form-field';
import { SegmentedControl } from '../segmented-control/segmented-control';
import { TextField } from '../text-field/text-field';
import { TimeSource, reading } from '../time-source';

export interface TimeBounds {
  readonly start: number;
  readonly end: number;
}

function utc(ms: number) {
  return new Date(ms).toISOString().slice(0, -1).replace('T', ' ');
}

function parseUtc(text: string) {
  const ms = Date.parse(text.replace(' ', 'T') + 'Z');
  return Number.isFinite(ms) && utc(ms) === text ? ms : null;
}

@Component({
  selector: 'tutti-time-conductor',
  imports: [Button, FormField, SegmentedControl, TextField],
  templateUrl: './time-conductor.html',
  styleUrl: './time-conductor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TimeConductor {
  readonly source = input.required<TimeSource>();
  readonly label = input('Studio clock');
  readonly bounds = model<TimeBounds | null>(null);
  protected readonly fixed = linkedSignal(() => this.bounds() !== null);
  private readonly now = reading(this.source, () => !this.fixed());
  protected readonly live = computed(() => utc(this.now()).slice(0, 19) + ' UTC');

  protected readonly start = linkedSignal(() => utc(this.bounds()?.start ?? this.now() - 1800000));
  protected readonly end = linkedSignal(() => utc(this.bounds()?.end ?? this.now()));
  protected readonly startError = computed(() =>
    parseUtc(this.start()) === null ? 'Enter a valid UTC start.' : '',
  );
  protected readonly endError = computed(() => {
    const start = parseUtc(this.start());
    const end = parseUtc(this.end());
    if (end === null) return 'Enter a valid UTC end.';
    return start !== null && end <= start ? 'End must be after start.' : '';
  });

  protected select(fixed: boolean) {
    if (fixed === this.fixed()) return;
    if (fixed) {
      const now = this.source().now();
      this.start.set(utc(now - 1800000));
      this.end.set(utc(now));
    } else {
      this.bounds.set(null);
    }
    this.fixed.set(fixed);
  }

  protected apply() {
    const start = parseUtc(this.start());
    const end = parseUtc(this.end());
    if (start !== null && end !== null && end > start) this.bounds.set({ start, end });
  }
}
