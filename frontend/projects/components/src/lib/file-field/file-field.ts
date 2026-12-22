import { ChangeDetectionStrategy, Component, inject, output } from '@angular/core';
import { TUTTI_FORM_FIELD } from '../form-field/form-field-context';

@Component({
  selector: 'tutti-file-field',
  templateUrl: './file-field.html',
  styleUrl: './file-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FileField {
  protected readonly field = inject(TUTTI_FORM_FIELD);
  protected readonly id = this.field.claimLabel();
  readonly filenameChange = output<string | null>();
}
