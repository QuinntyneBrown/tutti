import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * A preformatted block for docs and plain output (design system `.output`): canvas ground, 1px line,
 * 12.5px mono, wraps, scrolls past 22rem and takes focus so keyboard users can scroll it.
 * Pass the text as `code` so its line breaks survive template whitespace handling.
 */
@Component({
  selector: 'tutti-code-block',
  templateUrl: './code-block.html',
  styleUrl: './code-block.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CodeBlock {
  readonly code = input.required<string>();
  /** Accessible name of the scrollable block. */
  readonly label = input<string>();
}
