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
  viewChildren,
} from '@angular/core';
import { TUTTI_FORM_FIELD } from '../form-field/form-field-context';

export type SegmentedValue = string | number;

/** An option: a bare value shown as is, or a value with its label. */
export type SegmentedOption =
  SegmentedValue | { readonly value: SegmentedValue; readonly label: string };

/**
 * Magic Patterns `Segmented`: a one-of-few choice drawn as 28px options inside a
 * 1px-lined well. A `role="radiogroup"` of `role="radio"` buttons; Tab reaches
 * each option, Enter or Space selects it, and the arrow keys move and select.
 * Inside a `tutti-form-field` the field label names the group; otherwise give
 * `ariaLabel`. Works with `[(value)]` and Angular signal forms.
 */
@Component({
  selector: 'tutti-segmented-control',
  templateUrl: './segmented-control.html',
  styleUrl: './segmented-control.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'segmented',
    role: 'radiogroup',
    '[class.segmented--mono]': 'mono()',
    '[class.segmented--tiles]': 'tiles()',
    '[attr.aria-label]': 'ariaLabel() || null',
    '[attr.aria-labelledby]': 'ariaLabel() ? null : labelledBy',
    '[attr.aria-describedby]': 'describedBy()',
    '[attr.aria-disabled]': 'disabled() ? "true" : null',
    '[attr.aria-invalid]': 'ariaInvalid()',
  },
})
export class SegmentedControl {
  private readonly field = inject(TUTTI_FORM_FIELD, { optional: true });
  private readonly buttons = viewChildren<ElementRef<HTMLButtonElement>>('option');

  readonly options = input<readonly SegmentedOption[]>([]);
  readonly value = model<SegmentedValue | null>(null);
  readonly mono = input(false, { transform: booleanAttribute });
  /** Separate tiles that share the row, for touch (MP Tablet mode). */
  readonly tiles = input(false, { transform: booleanAttribute });
  readonly ariaLabel = input<string | undefined>(undefined);
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly labelledBy = this.field?.labelId ?? null;
  protected readonly describedBy = computed(() => this.field?.describedBy() ?? null);
  protected readonly ariaInvalid = computed(() =>
    this.invalid() || this.field?.invalid() ? 'true' : null,
  );
  protected readonly items = computed(() =>
    this.options().map((option) =>
      typeof option === 'object' ? option : { value: option, label: String(option) },
    ),
  );

  /** Focuses the selected option, or the first one. */
  focus(options?: FocusOptions): void {
    const index = Math.max(
      0,
      this.items().findIndex((item) => item.value === this.value()),
    );
    this.buttons()[index]?.nativeElement.focus(options);
  }

  protected select(value: SegmentedValue): void {
    if (!this.disabled()) {
      this.value.set(value);
    }
  }

  protected onKeydown(event: KeyboardEvent, index: number): void {
    const step =
      event.key === 'ArrowRight' || event.key === 'ArrowDown'
        ? 1
        : event.key === 'ArrowLeft' || event.key === 'ArrowUp'
          ? -1
          : 0;
    if (!step || this.disabled()) {
      return;
    }
    event.preventDefault();
    const items = this.items();
    const next = (index + step + items.length) % items.length;
    this.select(items[next].value);
    this.buttons()[next]?.nativeElement.focus();
  }
}
