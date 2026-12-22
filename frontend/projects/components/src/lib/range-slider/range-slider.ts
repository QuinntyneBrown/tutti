import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  inject,
  input,
  model,
} from '@angular/core';
import { Button } from '../button/button';
import { TUTTI_FORM_FIELD } from '../form-field/form-field-context';

let nextSliderId = 0;

/**
 * Bounded numeric range slider (L2-215): displays the current value with optional unit,
 * min/max bounds, keyboard stepping (arrows, Home, End) and an optional Reset action.
 */
@Component({
  selector: 'tutti-range-slider',
  imports: [Button],
  templateUrl: './range-slider.html',
  styleUrl: './range-slider.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RangeSlider {
  protected readonly field = inject(TUTTI_FORM_FIELD, { optional: true });
  protected readonly id = this.field ? this.field.claimLabel() : `tutti-range-slider-${++nextSliderId}`;

  readonly value = model<number>(0);
  readonly min = input<number>(0);
  readonly max = input<number>(100);
  readonly step = input<number>(1);
  readonly defaultValue = input<number | null>(null);
  readonly unit = input<string>('');
  readonly label = input<string>('');
  readonly showBounds = input(true, { transform: booleanAttribute });
  readonly disabled = input(false, { transform: booleanAttribute });

  protected readonly clamped = computed(() => clamp(this.value(), this.min(), this.max()));
  protected readonly formatted = computed(() => `${this.clamped()}${this.unit()}`);
  protected readonly minLabel = computed(() => `${this.min()}${this.unit()}`);
  protected readonly maxLabel = computed(() => `${this.max()}${this.unit()}`);
  protected readonly canReset = computed(() => {
    const def = this.defaultValue();
    return def !== null && !this.disabled() && this.clamped() !== clamp(def, this.min(), this.max());
  });

  protected onInput(raw: string): void {
    const parsed = Number(raw);
    if (Number.isFinite(parsed)) {
      this.value.set(clamp(parsed, this.min(), this.max()));
    }
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (this.disabled()) return;
    if (event.key === 'Home') {
      event.preventDefault();
      this.value.set(this.min());
    } else if (event.key === 'End') {
      event.preventDefault();
      this.value.set(this.max());
    }
  }

  protected reset(): void {
    const def = this.defaultValue();
    if (def === null || this.disabled()) return;
    this.value.set(clamp(def, this.min(), this.max()));
  }
}

function clamp(v: number, min: number, max: number): number {
  const lo = Math.min(min, max);
  const hi = Math.max(min, max);
  return Math.min(hi, Math.max(lo, v));
}
