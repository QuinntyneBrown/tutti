import { ChangeDetectionStrategy, Component, inject, input, model } from '@angular/core';
import { TUTTI_FORM_FIELD } from '../form-field/form-field-context';

@Component({
  selector: 'tutti-suggestion-field',
  templateUrl: './suggestion-field.html',
  styleUrl: './suggestion-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SuggestionField {
  protected readonly field = inject(TUTTI_FORM_FIELD);
  protected readonly id = this.field.claimLabel();
  readonly value = model('');
  readonly suggestions = input.required<readonly string[]>();
}
