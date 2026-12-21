import {
  ChangeDetectionStrategy,
  Component,
  Directive,
  ElementRef,
  afterRenderEffect,
  booleanAttribute,
  inject,
  input,
  model,
  output,
  untracked,
  viewChild,
} from '@angular/core';
import { CdkScrollable } from '@angular/cdk/scrolling';
import { Icon } from '../icon/icon';
import { IconButton } from '../icon-button/icon-button';
import { restoreFocus, trapTab } from '../dialog/focus';
import { OpenDialogs } from '../dialog/open-dialogs';

let nextId = 0;

/** Marks content projected into the drawer eyebrow, before the title: kind tag, status label. */
@Directive({ selector: '[tuttiDrawerEyebrow]' })
export class DrawerEyebrow {}

/** Marks content projected into the drawer footer: the actions the status allows (L2-038). */
@Directive({ selector: '[tuttiDrawerFooter]' })
export class DrawerFooter {}

/**
 * Magic Patterns' Drawer: a modal panel from the right edge over the scrim (job detail, this
 * computer's settings); full width under 768px, 36rem from 768px, wide up to min(64rem, 92vw).
 * Bind `[(open)]`. Focus moves to Close on open, Tab is trapped, Escape, Close and a click on the
 * scrim close it, and focus returns to the opener. While a dialog is open over it (Leave, consent,
 * Cancel job), it drops its scrim (`drawer--under-dialog`), so the page is dimmed once.
 */
@Component({
  selector: 'tutti-drawer',
  templateUrl: './drawer.html',
  styleUrl: './drawer.scss',
  imports: [Icon, IconButton, CdkScrollable],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Drawer {
  readonly open = model(false);
  readonly heading = input.required<string>();
  /** Muted text after the projected eyebrow content, e.g. "Running on Kofi's ThinkPad". */
  readonly eyebrow = input<string>();
  readonly wide = input(false, { transform: booleanAttribute });
  /** Wraps the body in `.drawer__content` (20px/24px padding, 24px between sections). */
  readonly padded = input(true, { transform: booleanAttribute });
  readonly closeLabel = input('Close');
  /** Emits when the user closes the drawer (Escape, Close or the scrim). */
  readonly closed = output<void>();

  protected readonly titleId = `tutti-drawer-${++nextId}-title`;
  protected readonly underDialog = inject(OpenDialogs).any;

  private readonly closeButton = viewChild('closeButton', { read: ElementRef<HTMLElement> });
  private opener: HTMLElement | null = null;

  constructor() {
    afterRenderEffect(() => {
      const close = this.closeButton()?.nativeElement;
      untracked(() => (close ? this.onOpened(close) : this.onClosed()));
    });
  }

  close(): void {
    if (!this.open()) return;
    this.open.set(false);
    this.closed.emit();
  }

  protected onScrimClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) this.close();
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

  private onOpened(close: HTMLElement): void {
    if (this.opener) return;
    this.opener = document.activeElement as HTMLElement | null;
    close.focus();
  }

  private onClosed(): void {
    const opener = this.opener;
    this.opener = null;
    restoreFocus(opener);
  }
}
