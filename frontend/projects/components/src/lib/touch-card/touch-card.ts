import { ChangeDetectionStrategy, Component, ElementRef, booleanAttribute, computed, inject, input } from '@angular/core';
import { Icon, type IconName } from '../icon/icon';

/** The colour of a card's icon. The words beside it always say the same. */
export type TouchCardTone = 'quiet' | 'running' | 'ok' | 'warn' | 'bad';

/**
 * A card that is one large target (MP Tablet mode): an icon, a title and a line about it. Put it on an
 * `<a>` or a `<button>`; on any other element it is a fact without a chevron. `attention` draws the
 * border of something that waits for the owner.
 */
@Component({
  selector: '[tutti-touch-card]',
  templateUrl: './touch-card.html',
  styleUrl: './touch-card.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[class]': "'touch-card' + (attention() ? ' touch-card--attention' : '') + (tappable ? ' touch-card--tappable' : '')",
    '[attr.type]': "tag === 'BUTTON' ? 'button' : null",
  },
})
export class TouchCard {
  protected readonly tag = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement.tagName;
  protected readonly tappable = this.tag === 'A' || this.tag === 'BUTTON';
  readonly heading = input.required<string>();
  readonly detail = input('');
  readonly icon = input<IconName>();
  readonly tone = input<TouchCardTone>('quiet');
  readonly attention = input(false, { transform: booleanAttribute });
  protected readonly iconClass = computed(() => `touch-card__icon touch-card__icon--${this.tone()}`);
}
