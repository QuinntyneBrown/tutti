import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  computed,
  inject,
  input,
  model,
  output,
  viewChild,
} from '@angular/core';
import { TUTTI_FORM_FIELD, joinIds, uniqueId } from '../form-field/form-field-context';

const COUNT = new Intl.NumberFormat('en-US');

/**
 * Multi-line input with the text field's look and relaxed leading. `counter`
 * shows "used / limit" in 11px mono under it (the job prompt); `mono` is the
 * 12px join-code variant. Works with `[(value)]` and Angular signal forms.
 */
@Component({
  selector: 'tutti-textarea',
  templateUrl: './textarea.html',
  styleUrl: './textarea.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Textarea {
  private readonly field = inject(TUTTI_FORM_FIELD, { optional: true });
  private readonly ownId = this.field?.claimLabel() ?? uniqueId('textarea');
  private readonly textareaRef = viewChild.required<ElementRef<HTMLTextAreaElement>>('textarea');

  readonly value = model('');
  readonly rows = input(4);
  readonly mono = input(false, { transform: booleanAttribute });
  readonly counter = input(false, { transform: booleanAttribute });
  readonly maxlength = input<number | undefined>(undefined);
  readonly placeholder = input('');
  readonly name = input('');
  readonly inputId = input<string | undefined>(undefined);
  readonly ariaLabel = input<string | undefined>(undefined);
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly readonly = input(false, { transform: booleanAttribute });
  readonly required = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly id = computed(() => this.inputId() ?? this.ownId);
  protected readonly counterId = `${this.ownId}-counter`;
  protected readonly count = computed(() => {
    const max = this.maxlength();
    const used = COUNT.format(this.value().length);
    return max === undefined ? used : `${used} / ${COUNT.format(max)}`;
  });
  protected readonly ariaInvalid = computed(() =>
    this.invalid() || this.field?.invalid() ? 'true' : null,
  );
  protected readonly describedBy = computed(() =>
    joinIds(this.field?.describedBy(), this.counter() ? this.counterId : null),
  );

  focus(options?: FocusOptions): void {
    this.textareaRef().nativeElement.focus(options);
  }

  protected onInput(event: Event): void {
    this.value.set((event.target as HTMLTextAreaElement).value);
  }
}
