import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  booleanAttribute,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { Icon } from '../icon/icon';

/**
 * Copies a text and says so for a moment (Magic Patterns `CopyButton`): a 32px bordered button with
 * a copy icon and "Copy", which turns to a green check and "Copied" for 1.6 s. `compact` is icon-only,
 * for a fingerprint or a code block. Screen readers hear `announce` ("Token copied to the clipboard")
 * from a polite live region. `<tutti-copy-button [text]="token" announce="Token copied to the clipboard" />`
 */
@Component({
  selector: 'tutti-copy-button',
  templateUrl: './copy-button.html',
  styleUrl: './copy-button.scss',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'copy-button', '[class.copy-button--compact]': 'compact()' },
})
export class CopyButton {
  readonly text = input.required<string>();
  /** The button's visible label, and a compact one's accessible name, before it is pressed. */
  readonly label = input('Copy');
  /** A fuller accessible name that starts with the visible label, such as "Copy address" (WCAG 2.5.3). */
  readonly name = input('');
  readonly compact = input(false, { transform: booleanAttribute });
  /** What the live region says once copied. */
  readonly announce = input('Copied to the clipboard');
  readonly copied = output<void>();

  protected readonly done = signal(false);
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected copy(): void {
    navigator.clipboard?.writeText(this.text()).catch(() => undefined);
    this.done.set(true);
    this.copied.emit();
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.done.set(false), 1600);
  }
}
