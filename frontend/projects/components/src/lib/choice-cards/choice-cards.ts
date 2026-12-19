import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Button } from '../button/button';
import { Icon, type IconName } from '../icon/icon';

/** One choice on the welcome page. */
export interface ChoiceCard {
  readonly id: string;
  readonly icon: IconName;
  readonly title: string;
  readonly text: string;
  /** The button's label. */
  readonly action: string;
  /** The main choice gets a primary button; the others secondary. */
  readonly primary?: boolean;
}

let nextId = 0;

/**
 * Welcome choice cards (MP Welcome screen, L2-035): side by side from 768 px,
 * joined by a 1px line inside one 12px-radius frame. Each card is a section
 * labelled by its h2, with a 36px icon tile, a line of text and a
 * bottom-left button that emits `choose` with the card's id.
 */
@Component({
  selector: 'tutti-choice-cards',
  templateUrl: './choice-cards.html',
  styleUrl: './choice-cards.scss',
  imports: [Button, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'choice-cards' },
})
export class ChoiceCards {
  readonly choices = input.required<readonly ChoiceCard[]>();
  readonly choose = output<string>();

  protected readonly idPrefix = `tutti-choice-${nextId++}`;
}
