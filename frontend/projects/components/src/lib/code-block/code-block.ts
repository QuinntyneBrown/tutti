import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CopyButton } from '../copy-button/copy-button';

/**
 * A preformatted block for docs and plain output (design system `.output`): canvas ground, 1px line,
 * 12.5px mono, wraps, scrolls past 22rem and takes focus so keyboard users can scroll it.
 * Pass the text as `code` so its line breaks survive template whitespace handling. With `copy`, a compact Copy
 * button named by it sits in the top right corner and the lines don't wrap (MP TrustGuide Code, L2-077).
 */
@Component({
  selector: 'tutti-code-block',
  templateUrl: './code-block.html',
  styleUrl: './code-block.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CopyButton],
  host: { class: 'code-block', '[class.code-block--copy]': '!!copy()' },
})
export class CodeBlock {
  readonly code = input.required<string>();
  /** Accessible name of the scrollable block. */
  readonly label = input<string>();
  /** The name of a compact Copy button for the code, such as "Copy curl command"; none when empty. */
  readonly copy = input<string>();
}
