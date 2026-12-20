import { ChangeDetectionStrategy, Component, ElementRef, afterNextRender, booleanAttribute, inject, Injector, input, model, output, signal, viewChild } from '@angular/core';
import { Button } from '../button/button';
import { FormField } from '../form-field/form-field';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';
import { TextField } from '../text-field/text-field';

/**
 * Values the owner adds and removes, one per row (design system Entry list, MP ClientDrawer Allowed web origins, L2-078):
 * a bordered list of mono values, each with a remove button named after it, and a labelled field with Add. It only
 * asks: `add` with the trimmed draft (Add or Enter) and `remove` with a value; its parent checks, changes `entries` and
 * calls `clear()`. `draftChange` says when the owner types, so a parent can drop its last refusal. After a removal, focus moves to the next remove button, or to the field, and a live region says so.
 */
@Component({
  selector: 'tutti-entry-list',
  imports: [FormField, TextField, Button, IconButton, Icon],
  templateUrl: './entry-list.html',
  styleUrl: './entry-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EntryList {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly entries = input.required<readonly string[]>();
  /** The list's accessible name, such as "Allowed origins". */
  readonly label = input.required<string>();
  readonly fieldLabel = input('Add');
  readonly help = input('');
  readonly error = input('');
  readonly placeholder = input('');
  readonly disabled = input(false, { transform: booleanAttribute });
  readonly draft = model('');
  readonly add = output<string>();
  readonly remove = output<string>();

  private readonly field = viewChild.required(TextField);
  protected readonly announcement = signal('');

  /**
   * Empties the field: the parent calls it once it has added the value. It sets the field's own value, not only
   * `draft`: when Enter comes before the page renders the typing, `draft` goes from "" back to "" as far as the
   * binding knows, and the field would keep the text.
   */
  clear(): void {
    this.field().value.set('');
    this.draft.set('');
  }

  protected requestAdd(event?: Event): void {
    event?.preventDefault();
    if (this.disabled()) return;
    this.add.emit(this.draft().trim());
  }

  protected requestRemove(entry: string, index: number): void {
    if (this.disabled()) return;
    this.remove.emit(entry);
    this.announcement.set(`Removed ${entry}`);
    afterNextRender(
      () => {
        const buttons = this.host.nativeElement.querySelectorAll<HTMLButtonElement>('.entry-list__remove');
        const next = buttons[Math.min(index, buttons.length - 1)];
        if (next) next.focus();
        else this.field().focus();
      },
      { injector: this.injector },
    );
  }
}
