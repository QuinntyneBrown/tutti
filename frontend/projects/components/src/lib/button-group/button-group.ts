import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';

/** One choice in a button group. */
export interface ButtonGroupOption<T extends string = string> {
  readonly value: T;
  readonly label: string;
  readonly disabled?: boolean;
}

/**
 * Joined secondary buttons for one choice among a few, where each choice is an
 * action rather than a setting (use the segmented control for settings).
 * `<tutti-button-group label="Range" [options]="ranges" [(value)]="range" />`
 */
@Component({
  selector: 'tutti-button-group',
  templateUrl: './button-group.html',
  styleUrl: './button-group.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'button-group',
    role: 'group',
    '[attr.aria-label]': 'label()',
  },
})
export class ButtonGroup<T extends string = string> {
  /** Names the choice for assistive technology. */
  readonly label = input.required<string>();
  readonly options = input.required<readonly ButtonGroupOption<T>[]>();
  /** The pressed option's value. */
  readonly value = model<T | null>(null);

  protected choose(option: ButtonGroupOption<T>): void {
    this.value.set(option.value);
  }
}
