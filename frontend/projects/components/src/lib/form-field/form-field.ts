import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  input,
  signal,
} from '@angular/core';
import { Icon } from '../icon/icon';
import { TUTTI_FORM_FIELD, type FormFieldContext, joinIds, uniqueId } from './form-field-context';

/**
 * Magic Patterns `Field`: a 14px medium label (with "(optional)"), the control,
 * then 12px help, or an error with a circle-x that replaces the help. A warning
 * sits under the help as a status. The control inside takes its id, its
 * aria-describedby and aria-invalid from the field:
 *
 * `<tutti-form-field label="Computer name" help="…"><tutti-text-field [(value)]="name" /></tutti-form-field>`
 */
@Component({
  selector: 'tutti-form-field',
  templateUrl: './form-field.html',
  styleUrl: './form-field.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'field' },
  providers: [{ provide: TUTTI_FORM_FIELD, useExisting: FormField }],
})
export class FormField implements FormFieldContext {
  readonly label = input.required<string>();
  readonly optional = input(false, { transform: booleanAttribute });
  readonly help = input('');
  readonly error = input('');
  readonly warning = input('');

  readonly controlId = uniqueId('field');
  readonly labelId = `${this.controlId}-label`;
  protected readonly helpId = `${this.controlId}-help`;
  protected readonly errorId = `${this.controlId}-error`;
  protected readonly warningId = `${this.controlId}-warning`;
  private readonly labelClaimed = signal(false);

  protected readonly labelFor = computed(() => (this.labelClaimed() ? this.controlId : null));
  readonly invalid = computed(() => !!this.error());
  readonly describedBy = computed(() =>
    this.error()
      ? this.errorId
      : joinIds(this.help() ? this.helpId : null, this.warning() ? this.warningId : null),
  );

  claimLabel(): string {
    this.labelClaimed.set(true);
    return this.controlId;
  }
}
