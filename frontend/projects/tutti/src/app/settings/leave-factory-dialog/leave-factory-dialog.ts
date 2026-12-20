import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, model, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Button, Dialog, DialogFooter, DialogText, InlineMessage, ToastService } from '@tutti/components';
import { FactoryStore } from '../../core/factory-store';

/**
 * Leave the factory (L2-040 AC2, L2-006; MP LeaveFactoryDialog): warns how many jobs running
 * here go back to the queue, and leaves only after confirming, with POST /api/factory/leave
 * `{ runningJobs: "requeue" }`. Then the welcome page and "Left <factory name>".
 */
@Component({
  selector: 'app-leave-factory-dialog',
  imports: [Dialog, DialogFooter, DialogText, InlineMessage, Button],
  templateUrl: './leave-factory-dialog.html',
  styleUrl: './leave-factory-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LeaveFactoryDialog {
  private readonly http = inject(HttpClient);
  private readonly store = inject(FactoryStore);
  private readonly router = inject(Router);
  private readonly toasts = inject(ToastService);

  readonly open = model(false);
  readonly factoryName = input.required<string>();
  /** Titles of the jobs running on this computer. */
  readonly running = input<readonly string[]>([]);

  protected readonly busy = signal(false);
  protected readonly failed = signal<string | null>(null);
  protected readonly requeue = computed(() => {
    const titles = this.running();
    if (!titles.length) return null;
    if (titles.length === 1) return { lead: '1 job running here, ', titles, tail: ', goes back to the queue for another computer.' };
    return { lead: `${titles.length} jobs running here go back to the queue for other computers: `, titles, tail: '.' };
  });

  protected cancel(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected confirm(): void {
    if (this.busy()) return;
    const name = this.factoryName();
    this.busy.set(true);
    this.failed.set(null);
    this.http.post('/api/factory/leave', { runningJobs: 'requeue' }).subscribe({
      next: () => this.left(name),
      // 404: this computer isn't in a factory any more, which is what leaving asks for.
      error: (error: HttpErrorResponse) => {
        if (error.status === 404) {
          this.left(name);
          return;
        }
        this.busy.set(false);
        this.failed.set("Tutti on this computer didn't answer. Try again.");
      },
    });
  }

  private left(name: string): void {
    this.store.left();
    this.toasts.show({ tone: 'success', title: `Left ${name}` });
    this.busy.set(false);
    this.open.set(false);
    void this.router.navigateByUrl('/welcome');
  }
}
