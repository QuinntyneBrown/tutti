import { ChangeDetectionStrategy, Component, ViewEncapsulation, input } from '@angular/core';

/**
 * Numbered steps for a task done once on another device (design system Steps, MP TrustGuide Steps, L2-077):
 * a native ordered list numbered by CSS, each number in a 20px round tile, and an optional note under it.
 * Holds `<li tuttiStep>` items, which are projected, so the styles are not encapsulated and are scoped to `.steps`.
 */
@Component({
  selector: 'tutti-steps',
  templateUrl: './steps.html',
  styleUrl: './steps.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  encapsulation: ViewEncapsulation.None,
  host: { class: 'steps' },
})
export class Steps {
  /** A note under the steps, such as which step people miss. */
  readonly note = input('');
}

/** One step of `<tutti-steps>`: its text is kept in one span, so it wraps as prose beside the number. */
@Component({
  selector: 'li[tuttiStep]',
  templateUrl: './step-item.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'steps__item' },
})
export class StepItem {}
