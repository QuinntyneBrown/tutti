import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  computed,
  input,
  model,
  output,
  viewChildren,
} from '@angular/core';
import { uniqueId } from '../form-field/form-field-context';

/** One answer of a radio group, with optional muted description. */
export interface RadioOption {
  readonly value: string;
  readonly label: string;
  readonly description?: string;
  readonly disabled?: boolean;
}

export type RadioOrientation = 'vertical' | 'horizontal';

/**
 * Native radios sharing a name inside a <fieldset> whose <legend> asks the
 * question; the browser gives the arrow keys. Vertical by default, horizontal
 * for short labels. Works with `[(value)]` and Angular signal forms.
 */
@Component({
  selector: 'tutti-radio-group',
  templateUrl: './radio-group.html',
  styleUrl: './radio-group.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RadioGroup {
  private readonly radios = viewChildren<ElementRef<HTMLInputElement>>('radio');
  private readonly ownName = uniqueId('radio-group');

  readonly legend = input.required<string>();
  readonly options = input<readonly RadioOption[]>([]);
  readonly value = model<string | null>(null);
  readonly orientation = input<RadioOrientation>('vertical');
  readonly name = input('');
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly required = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly groupName = computed(() => this.name() || this.ownName);
  protected readonly ariaInvalid = computed(() => (this.invalid() ? 'true' : null));

  /** Focuses the checked radio, or the first one. */
  focus(options?: FocusOptions): void {
    const radios = this.radios().map((r) => r.nativeElement);
    (radios.find((r) => r.checked) ?? radios[0])?.focus(options);
  }

  protected choose(value: string): void {
    this.value.set(value);
  }
}
