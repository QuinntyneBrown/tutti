import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  inject,
} from '@angular/core';

/**
 * A form in a dialog or drawer: `<form tutti-form (submit)="save()">`. Fields
 * stack 20px apart; the browser's own validation is off (`novalidate`) because
 * each field shows its error. Submitting stays on the page, and once the page
 * has rendered the errors, focus moves to the first invalid field.
 */
@Component({
  selector: 'form[tutti-form]',
  templateUrl: './form.html',
  styleUrl: './form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'form',
    novalidate: '',
    '(submit)': 'onSubmit($event)',
  },
})
export class Form {
  private readonly host = inject<ElementRef<HTMLFormElement>>(ElementRef);
  private readonly injector = inject(Injector);

  /** Focuses the first control marked aria-invalid, if any. Returns whether it found one. */
  focusFirstInvalid(): boolean {
    const invalid = this.host.nativeElement.querySelector<HTMLElement>('[aria-invalid="true"]');
    invalid?.focus();
    return !!invalid;
  }

  protected onSubmit(event: Event): void {
    event.preventDefault();
    afterNextRender(() => this.focusFirstInvalid(), { injector: this.injector });
  }
}
