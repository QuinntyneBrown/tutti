import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Inline code on a native <code>: `<code tutti-code>npm run issues</code>`. */
@Component({
  selector: 'code[tutti-code]',
  templateUrl: './inline-code.html',
  styleUrl: './inline-code.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'code' },
})
export class InlineCode {}
