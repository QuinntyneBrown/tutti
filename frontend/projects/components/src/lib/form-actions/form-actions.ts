import { ChangeDetectionStrategy, Component } from '@angular/core';

/** The buttons at the end of a form: right-aligned, 8px apart, wrapping when narrow. */
@Component({
  selector: 'tutti-form-actions',
  templateUrl: './form-actions.html',
  styleUrl: './form-actions.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'form-actions' },
})
export class FormActions {}
