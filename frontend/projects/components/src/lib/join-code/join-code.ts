import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { Button } from '../button/button';
import { Icon } from '../icon/icon';

/**
 * Join code (Magic Patterns, L2-040 AC3): the factory's code in a mono well,
 * masked to dots with its dashes kept. Reveal shows it for `revealFor` ms
 * (60 s) or until Hide; Copy writes the real code to the clipboard and emits
 * `copied` so the page can confirm it.
 */
@Component({
  selector: 'tutti-join-code',
  templateUrl: './join-code.html',
  styleUrl: './join-code.scss',
  imports: [Button, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'join-code' },
})
export class JoinCode {
  readonly code = input.required<string>();
  readonly revealFor = input(60_000);
  /** Id of the visible label that names the code. */
  readonly labelledBy = input<string | undefined>(undefined);
  readonly copied = output<void>();

  protected readonly revealed = signal(false);
  protected readonly shown = computed(() =>
    this.revealed() ? this.code() : this.code().replace(/[^-]/g, '•'),
  );
  private timer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected toggleReveal(): void {
    clearTimeout(this.timer);
    const reveal = !this.revealed();
    this.revealed.set(reveal);
    if (reveal) {
      this.timer = setTimeout(() => this.revealed.set(false), this.revealFor());
    }
  }

  protected async copy(): Promise<void> {
    await navigator.clipboard?.writeText(this.code());
    this.copied.emit();
  }
}
