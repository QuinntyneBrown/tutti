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
  signal,
  viewChild,
} from '@angular/core';
import { Icon } from '../icon/icon';
import { TUTTI_FORM_FIELD, uniqueId } from '../form-field/form-field-context';

/**
 * Mono tags inside an input-shaped box, each with a × to remove, and a
 * borderless text field filling the row (capabilities in New job, labels in
 * Settings). Enter or comma adds the typed value; Backspace in an empty field
 * removes the last tag. Values are trimmed and kept unique.
 * Works with `[(value)]` and Angular signal forms.
 */
@Component({
  selector: 'tutti-tag-input',
  templateUrl: './tag-input.html',
  styleUrl: './tag-input.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'tag-input',
    '[class.tag-input--disabled]': 'disabled()',
    '[class.tag-input--invalid]': 'ariaInvalid() === "true"',
  },
})
export class TagInput {
  private readonly field = inject(TUTTI_FORM_FIELD, { optional: true });
  private readonly ownId = this.field?.claimLabel() ?? uniqueId('tag-input');
  private readonly fieldRef = viewChild.required<ElementRef<HTMLInputElement>>('field');

  readonly value = model<readonly string[]>([]);
  readonly placeholder = input('');
  readonly name = input('');
  readonly inputId = input<string | undefined>(undefined);
  readonly ariaLabel = input<string | undefined>(undefined);
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly draft = signal('');
  protected readonly id = computed(() => this.inputId() ?? this.ownId);
  protected readonly ariaInvalid = computed(() =>
    this.invalid() || this.field?.invalid() ? 'true' : null,
  );
  protected readonly describedBy = computed(() => this.field?.describedBy() ?? null);

  focus(options?: FocusOptions): void {
    this.fieldRef().nativeElement.focus(options);
  }

  protected onInput(event: Event): void {
    this.draft.set((event.target as HTMLInputElement).value);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' || event.key === ',') {
      event.preventDefault();
      this.add(this.draft());
    } else if (event.key === 'Backspace' && this.draft() === '' && this.value().length) {
      this.value.set(this.value().slice(0, -1));
    }
  }

  protected remove(tag: string): void {
    this.value.set(this.value().filter((t) => t !== tag));
  }

  private add(text: string): void {
    const tag = text.trim();
    if (tag && !this.value().includes(tag)) {
      this.value.set([...this.value(), tag]);
    }
    this.draft.set('');
    this.fieldRef().nativeElement.value = '';
  }
}
