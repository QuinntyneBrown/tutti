import { ChangeDetectionStrategy, Component, DOCUMENT, computed, inject, input, signal } from '@angular/core';
import { AccessItem, AccessList, Button, Icon, InlineMessage, PairingCode, Skeleton, ToastService } from '@tutti/components';
import { lastUsedText } from '../../core/client-tokens';
import { Clock } from '../../core/clock';
import { TabletsStore, type PairedTabletInfo } from '../../core/tablets-store';
import { RemoveTabletDialog } from '../remove-tablet-dialog/remove-tablet-dialog';

/** Tablets in Settings, Network (L2-304, MP Settings Network): the paired ones, Remove, and Pair a tablet with its code. */
@Component({
  selector: 'app-tablets-section',
  imports: [AccessItem, AccessList, Button, Icon, InlineMessage, PairingCode, RemoveTabletDialog, Skeleton],
  templateUrl: './tablets-section.html',
  styleUrl: './tablets-section.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TabletsSection {
  protected readonly store = inject(TabletsStore);
  private readonly toasts = inject(ToastService);
  private readonly document = inject(DOCUMENT);
  private readonly now = inject(Clock).now;
  /** Whether home network access is on. */
  readonly homeNetwork = input.required<boolean>();
  /** The address to open on the tablet, or null while this computer isn't on a network. */
  readonly address = input.required<string | null>();

  protected readonly asking = signal(false);
  protected readonly removing = signal<PairedTabletInfo | null>(null);
  protected readonly confirmOpen = signal(false);
  protected readonly rows = computed(() =>
    this.store.tablets().map((tablet) => {
      const paired = new Date(tablet.pairedAt).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' });
      return { tablet, detail: `Paired ${paired} · ${tablet.lastUsedAt ? `used ${this.used(tablet.lastUsedAt)}` : 'not used yet'}` };
    }),
  );
  protected readonly news = computed(() => {
    const news = this.store.news();
    if (!news) return '';
    return news === 'expired' ? 'The code no longer works. Make a new one.' : `${news.paired} is paired.`;
  });

  constructor() {
    this.store.load();
  }

  private used(at: string): string {
    const text = lastUsedText(at, this.now());
    return text.startsWith('Yesterday') ? `y${text.slice(1)}` : text;
  }

  protected pair(): void {
    if (this.asking()) return;
    this.asking.set(true);
    this.store.newCode().subscribe({
      next: () => this.asking.set(false),
      error: () => {
        this.asking.set(false);
        this.toasts.show({ tone: 'danger', title: 'No code was made', text: "Tutti's local service didn't answer. Try again in a moment." });
      },
    });
  }

  protected remove(tablet: PairedTabletInfo): void {
    this.removing.set(tablet);
    this.confirmOpen.set(true);
  }

  /** The row that had the focus is gone. */
  protected removed(): void {
    setTimeout(() => this.document.getElementById('settings-title')?.focus());
  }
}
