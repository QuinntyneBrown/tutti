import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  effect,
  inject,
  model,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { TUTTI_FORM_FIELD } from '../form-field/form-field-context';

/** A nullable quantity inside a labelled tutti-form-field. */
@Component({
  selector: 'tutti-number-field',
  templateUrl: './number-field.html',
  styleUrl: './number-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NumberField {
  protected readonly field = inject(TUTTI_FORM_FIELD);
  protected readonly id = this.field.claimLabel();
  protected readonly badInput = signal(false);
  private readonly control = viewChild.required<ElementRef<HTMLInputElement>>('control');

  readonly value = model<number | null>(null);
  readonly badInputChange = output<boolean>();

  constructor() {
    effect(() => {
      const value = this.value();
      const input = this.control().nativeElement;
      // Preserve the editing buffer (e.g. "2.") when the numeric value already matches.
      if (input.valueAsNumber !== value) input.value = value === null ? '' : String(value);
    });
  }

  protected edit(input: HTMLInputElement): void {
    // An incomplete exponent or sign also reads as an empty string.
    const invalid = input.validity.badInput || (input.value !== '' && !Number.isFinite(input.valueAsNumber));
    if (invalid !== this.badInput()) {
      this.badInput.set(invalid);
      this.badInputChange.emit(invalid);
    }
    if (!invalid) this.value.set(input.value === '' ? null : input.valueAsNumber);
  }
}
