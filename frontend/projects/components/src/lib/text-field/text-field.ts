import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  computed,
  effect,
  inject,
  input,
  model,
  output,
  viewChild,
} from '@angular/core';
import { Icon } from '../icon/icon';
import { TUTTI_FORM_FIELD, uniqueId } from '../form-field/form-field-context';

export type TextFieldSize = 'sm' | 'md' | 'lg';
export type TextFieldType = 'text' | 'email' | 'url' | 'password' | 'tel' | 'search' | 'date' | 'time';

/**
 * Magic Patterns input: a native <input class="input">, 36px on the canvas
 * ground. Machine values use `mono`; `search` is the 32px job search with a
 * magnifier inside; `code` is a pairing code. Inside a `tutti-form-field` it takes the field's label,
 * help and error. Works with `[(value)]` and Angular signal forms (`[formField]`).
 */
@Component({
  selector: 'tutti-text-field',
  templateUrl: './text-field.html',
  styleUrl: './text-field.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.search]': 'search()' },
})
export class TextField {
  private readonly field = inject(TUTTI_FORM_FIELD, { optional: true });
  private readonly ownId = this.field?.claimLabel() ?? uniqueId('text-field');
  private readonly inputRef = viewChild.required<ElementRef<HTMLInputElement>>('input');

  readonly value = model('');
  readonly type = input<TextFieldType>('text');
  readonly size = input<TextFieldSize>('md');
  readonly mono = input(false, { transform: booleanAttribute });
  readonly search = input(false, { transform: booleanAttribute });
  /** A short code of digits to type from another screen: large, centred, with the number keys of a touch screen. */
  readonly code = input(false, { transform: booleanAttribute });
  readonly placeholder = input('');
  readonly autocomplete = input('');
  readonly maxlength = input<number | undefined>(undefined);
  readonly name = input('');
  readonly inputId = input<string | undefined>(undefined);
  readonly ariaLabel = input<string | undefined>(undefined);
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly readonly = input(false, { transform: booleanAttribute });
  readonly required = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  /** Emitted on blur, so forms can mark the field touched. */
  readonly touch = output<void>();

  protected readonly id = computed(() => this.inputId() ?? this.ownId);
  protected readonly inputType = computed(() => (this.search() ? 'search' : this.type()));
  protected readonly sizeModifier = computed(() => (this.search() ? 'sm' : this.size()));
  protected readonly ariaInvalid = computed(() =>
    this.invalid() || this.field?.invalid() ? 'true' : null,
  );
  protected readonly describedBy = computed(() => this.field?.describedBy() ?? null);

  constructor() {
    // The input always shows the value. A [value] binding writes only when the value differs from what it wrote last,
    // so a value set back to "" before the page rendered the typing (Enter right after typing, then cleared) would
    // leave the typed text in the input.
    effect(() => {
      const value = this.value();
      const native = this.inputRef().nativeElement;
      if (native.value !== value) native.value = value;
    });
  }

  focus(options?: FocusOptions): void {
    this.inputRef().nativeElement.focus(options);
  }

  protected onInput(event: Event): void {
    this.value.set((event.target as HTMLInputElement).value);
  }
}
