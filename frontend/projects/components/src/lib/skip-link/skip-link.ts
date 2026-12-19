import { ChangeDetectionStrategy, Component, DOCUMENT, inject, input } from '@angular/core';

/**
 * The first focusable element on every page (L2-056 AC2): off screen until
 * focused, it jumps past the top bar. Activating it moves focus to the target,
 * which needs tabindex="-1" (usually `<main id="main">`).
 */
@Component({
  selector: 'tutti-skip-link',
  templateUrl: './skip-link.html',
  styleUrl: './skip-link.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SkipLink {
  private readonly document = inject(DOCUMENT);

  /** The id of the element to jump to. */
  readonly target = input('main');
  readonly label = input('Skip to content');

  protected skip(event: Event): void {
    const target = this.document.getElementById(this.target());
    if (!target) return;
    event.preventDefault();
    target.focus();
  }
}
