import { ChangeDetectionStrategy, Component, ElementRef, booleanAttribute, computed, inject, input } from '@angular/core';
import { Icon } from '../icon/icon';

export type LinkVariant = 'inline' | 'action';

/**
 * Links and text actions in Signal ink. Inline links are underlined (2px on
 * hover); text actions ("View job", "Join →") are semibold and underline only
 * on hover. Use an <a href> to navigate and a <button> to act:
 * `<a tutti-link href="/help">join code help</a>`,
 * `<button tutti-link variant="action" (click)="open()">View job</button>`.
 */
@Component({
  selector: 'a[tutti-link], button[tutti-link]',
  templateUrl: './link.html',
  styleUrl: './link.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': 'classes()',
    '[attr.type]': 'isButton ? "button" : null',
  },
})
export class Link {
  readonly variant = input<LinkVariant>('inline');
  /** Ends the text with a decorative arrow, as in "Join →". */
  readonly arrow = input(false, { transform: booleanAttribute });

  protected readonly isButton =
    inject<ElementRef<HTMLElement>>(ElementRef).nativeElement.tagName === 'BUTTON';

  protected readonly classes = computed(() => `link link--${this.variant()}`);
}
