import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, input, output, signal } from '@angular/core';
import { Button } from '../button/button';

/**
 * A code to type on another device (Magic Patterns Settings Network, L2-304): where to type it, the code in large
 * digits, how long it still works, and Cancel. It counts down by itself and says `expired` once the time is over.
 * The countdown isn't announced; a screen reader reads the code digit by digit.
 */
@Component({
  selector: 'tutti-pairing-code',
  templateUrl: './pairing-code.html',
  styleUrl: './pairing-code.scss',
  imports: [Button],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'pairing-code' },
})
export class PairingCode {
  /** Six digits. */
  readonly code = input.required<string>();
  /** The address to open on the other device. */
  readonly address = input.required<string>();
  /** When the code ends, as an ISO time. */
  readonly expiresAt = input.required<string>();
  readonly cancelled = output<void>();
  readonly expired = output<void>();

  private readonly now = signal(Date.now());
  private readonly seconds = computed(() => Math.max(0, Math.ceil((Date.parse(this.expiresAt()) - this.now()) / 1000)));
  protected readonly left = computed(() => `${Math.floor(this.seconds() / 60)}:${String(this.seconds() % 60).padStart(2, '0')}`);
  protected readonly grouped = computed(() => `${this.code().slice(0, 3)} ${this.code().slice(3)}`);
  protected readonly spelled = computed(() => [...this.code()].join(' '));

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
    const over = computed(() => this.seconds() === 0);
    effect(() => {
      if (over()) this.expired.emit();
    });
  }
}
