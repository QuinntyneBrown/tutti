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
import { TUTTI_FORM_FIELD, uniqueId } from '../form-field/form-field-context';

/** One option of a select; the value is shown when there is no label. */
export interface SelectOption {
  readonly value: string;
  readonly label?: string;
  readonly disabled?: boolean;
}

export type SelectSize = 'sm' | 'md';

/**
 * A native <select class="select"> with a small chevron. The job list's computer
 * filter is the 32px mono variant: `<tutti-select size="sm" mono [options]="computers" />`.
 * Works with `[(value)]` and Angular signal forms.
 */
@Component({
  selector: 'tutti-select',
  templateUrl: './select.html',
  styleUrl: './select.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Select {
  private readonly field = inject(TUTTI_FORM_FIELD, { optional: true });
  private readonly ownId = this.field?.claimLabel() ?? uniqueId('select');
  private readonly selectRef = viewChild.required<ElementRef<HTMLSelectElement>>('select');

  readonly value = model('');
  readonly options = input<readonly SelectOption[]>([]);
  readonly size = input<SelectSize>('md');
  readonly mono = input(false, { transform: booleanAttribute });
  readonly name = input('');
  readonly inputId = input<string | undefined>(undefined);
  readonly ariaLabel = input<string | undefined>(undefined);
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly required = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly id = computed(() => this.inputId() ?? this.ownId);
  protected readonly ariaInvalid = computed(() =>
    this.invalid() || this.field?.invalid() ? 'true' : null,
  );
  protected readonly describedBy = computed(() => this.field?.describedBy() ?? null);

  focus(options?: FocusOptions): void {
    this.selectRef().nativeElement.focus(options);
  }

  protected onChange(event: Event): void {
    this.value.set((event.target as HTMLSelectElement).value);
  }
}
