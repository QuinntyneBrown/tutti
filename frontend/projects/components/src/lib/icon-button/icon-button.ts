import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * A 36×36 icon-only button on a native <button>. The required label is its
 * accessible name and tooltip: `<button tutti-icon-button label="Settings">`.
 */
@Component({
  selector: 'button[tutti-icon-button]',
  templateUrl: './icon-button.html',
  styleUrl: './icon-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    class: 'icon-button',
    '[attr.type]': 'type()',
    '[attr.aria-label]': 'label()',
    '[attr.title]': 'label()',
  },
})
export class IconButton {
  readonly label = input.required<string>();
  readonly type = input<'button' | 'submit' | 'reset'>('button');
}
