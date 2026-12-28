import {
  ChangeDetectionStrategy,
  Component,
  Directive,
  DestroyRef,
  ElementRef,
  afterRenderEffect,
  effect,
  inject,
  booleanAttribute,
  computed,
  input,
  model,
  output,
  untracked,
  viewChild,
} from '@angular/core';
import { FullScreenToggle, TABLET_FULL_SCREEN } from '../full-screen-toggle/full-screen-toggle';
import { Icon } from '../icon/icon';
import { OpenDialogs } from './open-dialogs';
import { autofocusIn, firstFieldIn, focusableIn, restoreFocus, trapTab } from './focus';

export type DialogSize = 'sm' | 'md' | 'lg';

let nextId = 0;

/** Marks content projected into the dialog footer: `<button tutti-button tuttiDialogFooter>`. */
@Directive({ selector: '[tuttiDialogFooter]' })
export class DialogFooter {}

/** Marks optional action controls projected into the dialog header before the close button. */
@Directive({ selector: '[tuttiDialogHeaderAction]' })
export class DialogHeaderAction {}

/**
 * Magic Patterns' Dialog: a modal panel centred over the scrim, with a header (title, optional
 * description, ×), a scrolling body and a right-aligned footer. Bind `[(open)]`.
 * Focus moves to an `autofocus`/`data-autofocus` element, else the first field, else the first footer
 * button (the safe choice on confirmations); Tab is trapped; Escape and × close (not while busy);
 * focus returns to the opener. The scrim does not close it. While it is open, a drawer under it
 * drops its own scrim (`OpenDialogs`), so the page is dimmed once.
 */
@Component({
  selector: 'tutti-dialog',
  templateUrl: './dialog.html',
  styleUrl: './dialog.scss',
  imports: [FullScreenToggle, Icon],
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

  protected readonly tablet = inject(TABLET_FULL_SCREEN);
  protected readonly titleId = `tutti-dialog-${++nextId}-title`;
  protected readonly descriptionId = `tutti-dialog-${nextId}-description`;
  protected readonly panelClasses = computed(() => `dialog__panel dialog__panel--${this.size()}`);

  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');
  private opener: HTMLElement | null = null;

  constructor() {
    const dialogs = inject(OpenDialogs);
    let counted = false;
    const count = (open: boolean) => {
      if (open === counted) return;
      counted = open;
      if (open) dialogs.opened();
      else dialogs.closed();
    };
    effect(() => {
      const open = this.open();
      untracked(() => count(open));
    });
    inject(DestroyRef).onDestroy(() => count(false));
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
