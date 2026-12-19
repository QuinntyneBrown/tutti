import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  booleanAttribute,
  input,
  viewChild,
} from '@angular/core';
import { Icon, type IconName } from '../icon/icon';

export type ErrorPageTone = 'neutral' | 'danger';

/**
 * A whole-page error in the page body (the shell stays): an icon tile, the title as the page's h1,
 * text that says the effect and what still works, an optional reference id, and one recovery action
 * projected as content. On show, focus moves to the title (tabindex="-1").
 * Variants: offline (wifi-off), service unreachable (circle-x, danger), job not found.
 */
@Component({
  selector: 'tutti-error-page',
  templateUrl: './error-page.html',
  styleUrl: './error-page.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'error-page' },
})
export class ErrorPage {
  readonly heading = input.required<string>();
  readonly text = input<string>();
  readonly icon = input<IconName>('wifi-off');
  readonly tone = input<ErrorPageTone>('neutral');
  /** A reference id for support, shown as "Reference: <id>". */
  readonly reference = input<string>();
  /** Moves focus to the title when the page is shown. */
  readonly focusHeading = input(true, { transform: booleanAttribute });

  private readonly title = viewChild.required<ElementRef<HTMLElement>>('title');

  constructor() {
    afterNextRender(() => {
      if (this.focusHeading()) this.title().nativeElement.focus();
    });
  }
}
