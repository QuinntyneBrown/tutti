import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CopyButton } from '../copy-button/copy-button';
import { Icon } from '../icon/icon';

/**
 * The address client programs use (Magic Patterns Settings Network Address, L2-076): large and in mono in a surface
 * box, with Copy, named "Copy address". With no address it is a dashed note, "No address yet", with the projected
 * text saying what to do. `<tutti-address-field [address]="url" />`
 */
@Component({
  selector: 'tutti-address-field',
  templateUrl: './address-field.html',
  styleUrl: './address-field.scss',
  imports: [CopyButton, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'address-field', '[class.address-field--empty]': '!address()' },
})
export class AddressField {
  readonly address = input.required<string | null>();
  /** The Copy button's accessible name; its visible label stays "Copy". */
  readonly copyName = input('Copy address');
  readonly announce = input('Address copied to the clipboard');
  readonly emptyTitle = input('No address yet');
}
