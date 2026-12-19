import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  computed,
  input,
  model,
  output,
  viewChild,
} from '@angular/core';

/**
 * A native checkbox inside its label (the design system's .choice block) for
 * options that take effect when the form is saved. The projected text is the
 * label; `description` adds muted text inside it. Works with `[(checked)]` and
 * Angular signal forms: `<tutti-checkbox [(checked)]="openPr">Open a pull request when done</tutti-checkbox>`.
 */
@Component({
  selector: 'tutti-checkbox',
  templateUrl: './checkbox.html',
  styleUrl: './checkbox.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Checkbox {
  private readonly inputRef = viewChild.required<ElementRef<HTMLInputElement>>('box');

  readonly checked = model(false);
  /** For a parent of a partly checked group. */
  readonly indeterminate = input(false, { transform: booleanAttribute });
  readonly description = input('');
  readonly name = input('');
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly required = input(false, { transform: booleanAttribute });
  readonly invalid = input(false, { transform: booleanAttribute });
  readonly touch = output<void>();

  protected readonly ariaInvalid = computed(() => (this.invalid() ? 'true' : null));

  focus(options?: FocusOptions): void {
    this.inputRef().nativeElement.focus(options);
  }

  protected onChange(event: Event): void {
    this.checked.set((event.target as HTMLInputElement).checked);
  }
}
