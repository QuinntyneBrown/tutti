import { ChangeDetectionStrategy, Component } from '@angular/core';

/** The muted paragraphs of a dialog body, 12px apart (design system `.dialog__text`). */
@Component({
  selector: 'tutti-dialog-text',
  templateUrl: './dialog-text.html',
  styleUrl: './dialog-text.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'dialog__text' },
})
export class DialogText {}
