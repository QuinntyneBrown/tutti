import {
  ChangeDetectionStrategy,
  Component,
  Directive,
  ElementRef,
  afterRenderEffect,
  booleanAttribute,
  computed,
  input,
  model,
  output,
  untracked,
  viewChild,
} from '@angular/core';
import { Icon } from '../icon/icon';
import { autofocusIn, firstFieldIn, focusableIn, restoreFocus, trapTab } from './focus';

export type DialogSize = 'sm' | 'md' | 'lg';

let nextId = 0;

/** Marks content projected into the dialog footer: `<button tutti-button tuttiDialogFooter>`. */
@Directive({ selector: '[tuttiDialogFooter]' })
export class DialogFooter {}

/**
 * Magic Patterns' Dialog: a modal panel centred over the scrim, with a header (title, optional
 * description, ×), a scrolling body and a right-aligned footer. Bind `[(open)]`.
 * Focus moves to an `autofocus`/`data-autofocus` element, else the first field, else the first footer
 * button (the safe choice on confirmations); Tab is trapped; Escape and × close (not while busy);
 * focus returns to the opener. The scrim does not close it.
 */
@Component({
  selector: 'tutti-dialog',
  templateUrl: './dialog.html',
  styleUrl: './dialog.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dialog {
  readonly open = model(false);
  readonly heading = input.required<string>();
  readonly description = input<string>();
  readonly size = input<DialogSize>('md');
  readonly busy = input(false, { transform: booleanAttribute });
  readonly closeLabel = input('Close');
  /** Emits when the user closes the dialog (Escape or ×). */
  readonly closed = output<void>();

  protected readonly titleId = `tutti-dialog-${++nextId}-title`;
  protected readonly descriptionId = `tutti-dialog-${nextId}-description`;
  protected readonly panelClasses = computed(() => `dialog__panel dialog__panel--${this.size()}`);

  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');
  private opener: HTMLElement | null = null;

  constructor() {
    afterRenderEffect(() => {
      const panel = this.panel()?.nativeElement;
      untracked(() => (panel ? this.onOpened(panel) : this.onClosed()));
    });
  }

  close(): void {
    if (this.busy() || !this.open()) return;
    this.open.set(false);
    this.closed.emit();
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      this.close();
    } else if (event.key === 'Tab') {
      event.stopPropagation();
      trapTab(event, event.currentTarget as HTMLElement);
    }
  }

  private onOpened(panel: HTMLElement): void {
    if (this.opener) return;
    this.opener = document.activeElement as HTMLElement | null;
    const body = panel.querySelector('.dialog__body')!;
    const footer = panel.querySelector('.dialog__footer')!;
    const target =
      autofocusIn(panel) ?? firstFieldIn(body) ?? focusableIn(footer)[0] ?? focusableIn(panel)[0] ?? panel;
    target.focus();
  }

  private onClosed(): void {
    const opener = this.opener;
    this.opener = null;
    restoreFocus(opener);
  }
}
