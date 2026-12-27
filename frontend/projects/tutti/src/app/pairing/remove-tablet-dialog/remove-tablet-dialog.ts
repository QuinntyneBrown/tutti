import { ChangeDetectionStrategy, Component, effect, inject, input, model, output, signal, untracked } from '@angular/core';
import { Button, Dialog, DialogFooter, DialogText, InlineMessage } from '@tutti/components';
import { TabletsStore, type PairedTabletInfo } from '../../core/tablets-store';

/** Remove “<name>”? (L2-304 AC5): **Keep tablet** has the focus first. The tablet stays paired if the node doesn't answer. */
@Component({
  selector: 'app-remove-tablet-dialog',
  imports: [Button, Dialog, DialogFooter, DialogText, InlineMessage],
  templateUrl: './remove-tablet-dialog.html',
  styleUrl: './remove-tablet-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RemoveTabletDialog {
  private readonly store = inject(TabletsStore);
  readonly tablet = input<PairedTabletInfo | null>(null);
  readonly open = model(false);
  readonly removed = output<void>();
  protected readonly busy = signal(false);
  protected readonly failed = signal(false);

  constructor() {
    effect(() => {
      if (this.open()) untracked(() => this.failed.set(false));
    });
  }

  protected confirm(): void {
    const tablet = this.tablet();
    if (!tablet || this.busy()) return;
    this.busy.set(true);
    this.failed.set(false);
    this.store.remove(tablet.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.open.set(false);
        this.removed.emit();
      },
      error: () => {
        this.busy.set(false);
        this.failed.set(true);
      },
    });
  }
}
