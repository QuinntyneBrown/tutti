import { ChangeDetectionStrategy, Component, inject, model } from '@angular/core';
import { TUTTI_FORM_FIELD } from '../form-field/form-field-context';

@Component({
  selector: 'tutti-local-date-time',
  templateUrl: './local-date-time.html',
  styleUrl: './local-date-time.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LocalDateTime {
  protected readonly field = inject(TUTTI_FORM_FIELD);
  protected readonly id = this.field.claimLabel();
  readonly value = model('');
}
