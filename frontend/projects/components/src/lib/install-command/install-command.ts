import { ChangeDetectionStrategy, Component, DOCUMENT, DestroyRef, inject, input, signal } from '@angular/core';
import { Icon } from '../icon/icon';
import { PlaceholderTag } from '../placeholder-tag/placeholder-tag';

/**
 * A terminal install line with a Copy button (MP Tutti Site, Landing: InstallCommand).
 * "Copied" shows for 1.6 s after a copy and is announced politely.
 */
@Component({
  selector: 'tutti-install-command',
  templateUrl: './install-command.html',
  styleUrl: './install-command.scss',
  imports: [Icon, PlaceholderTag],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'install-command' },
})
export class InstallCommand {
  private readonly document = inject(DOCUMENT);

  readonly command = input.required<string>();
  readonly version = input('');
  /** Tags the version as not final. */
  readonly placeholder = input(false);

  protected readonly copied = signal(false);
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected copy(): void {
    this.document.defaultView?.navigator.clipboard?.writeText(this.command()).catch(() => undefined);
    this.copied.set(true);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => this.copied.set(false), 1600);
  }
}
