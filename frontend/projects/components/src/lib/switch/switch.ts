import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  booleanAttribute,
  input,
  model,
  output,
  viewChild,
} from '@angular/core';

/**
 * Magic Patterns `Switch`: a 40×24 track with a 16px knob on a
 * `<button role="switch">`, for settings that apply at once. `label` is its
 * accessible name and repeats any visible text projected beside it.
 *
 * `manual` makes it ask instead of act: a click emits `toggleRequest` with the
 * wanted state and leaves `checked` alone, so turning Accept jobs on can show
 * the consent dialog first (L2-049). Works with `[(checked)]` and signal forms.
 */
@Component({
  selector: 'tutti-switch',
  templateUrl: './switch.html',
  styleUrl: './switch.scss',
  imports: [NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.switch--label-before]': 'labelBefore()' },
})
export class Switch {
  private readonly controlRef = viewChild.required<ElementRef<HTMLButtonElement>>('control');

  readonly checked = model(false);
  readonly label = input.required<string>();
  readonly manual = input(false, { transform: booleanAttribute });
  /** Visible text first and the switch at the row's end (MP New job "Push commits"). */
  readonly labelBefore = input(false, { transform: booleanAttribute });
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly name = input('');
  readonly toggleRequest = output<boolean>();
  readonly touch = output<void>();

  focus(options?: FocusOptions): void {
    this.controlRef().nativeElement.focus(options);
  }

  protected toggle(): void {
    const wanted = !this.checked();
    this.toggleRequest.emit(wanted);
    if (!this.manual()) {
      this.checked.set(wanted);
    }
  }
}
