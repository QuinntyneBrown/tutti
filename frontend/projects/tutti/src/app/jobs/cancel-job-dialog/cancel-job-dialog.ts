import type { ChainLink } from '../../core/runs-after';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, input, model, output, signal } from '@angular/core';
import { Button, Dialog, DialogFooter, DialogText, InlineMessage } from '@tutti/components';

/**
 * Cancel a job (L2-038 AC5, L2-027; MP CancelJobDialog, mocks dialogs/cancel-job): asks first,
 * then sends POST /api/jobs/{id}/cancel. On 202, or 409 when the job finished first, it closes and
 * emits `done` so the drawer reloads the job; on any other failure it stays open and says so.
 * It names the jobs that wait on this one, which are cancelled with it (L2-032, issue 059).
 */
@Component({
  selector: 'app-cancel-job-dialog',
  imports: [Dialog, DialogFooter, DialogText, InlineMessage, Button],
  templateUrl: './cancel-job-dialog.html',
  styleUrl: './cancel-job-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CancelJobDialog {
  private readonly http = inject(HttpClient);

  readonly workflow = input(false);
  readonly blocked = input(false);
  readonly links = input<readonly ChainLink[]>();
  readonly open = model(false);
  readonly jobId = input.required<string>();
  readonly jobTitle = input.required<string>();
  /** The computer running the job, or null when it is not running yet. */
  readonly runningOn = input<string | null>(null);
  /** Titles of the Blocked jobs that wait on this one. */
  readonly waiting = input<readonly string[]>([]);
  /** The cancel was accepted, or the job had already finished. */
  readonly done = output<void>();

  protected readonly busy = signal(false);
  protected readonly failed = signal(false);
  protected readonly cascade = computed(() => {
    const blocked = this.links()?.filter(link => link.status === 'Blocked');
    if (blocked?.some(link => link.kind === 'workflow')) {
      return {
        lead: 'Cancelling this will also cancel ',
        titles: blocked.map(link => (link.kind === 'workflow' ? 'Workflow · ' : 'Job · ') + link.title),
      };
    }
    const titles = blocked?.map(link => link.title) ?? this.waiting();
    if (!titles.length) return null;
    const lead = titles.length === 1 ? '1 job waits on this one' : `${titles.length} jobs wait on this one`;
    return { lead: `${lead} and will be cancelled too: `, titles };
  });

  protected keep(): void {
    if (!this.busy()) this.open.set(false);
  }

  protected confirm(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.failed.set(false);
    this.http.post(this.workflow() ? `/api/workflows/${this.jobId()}/stop` : `/api/jobs/${this.jobId()}/cancel`, null).subscribe({
      next: () => this.finish(),
      error: (error: HttpErrorResponse) => {
        if (error.status === 409) {
          this.finish();
          return;
        }
        this.busy.set(false);
        this.failed.set(true);
      },
    });
  }

  private finish(): void {
    this.busy.set(false);
    this.open.set(false);
    this.done.emit();
  }
}
