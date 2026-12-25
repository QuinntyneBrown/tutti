import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Button, Icon } from '@tutti/components';
import type { WorkflowDecision as Decision, WorkflowPause } from '../workflow';
import { WorkflowDecision } from '../workflow-decision/workflow-decision';

const emailStatus: Record<WorkflowPause['email'], string> = {
  Off: 'Email off',
  Pending: 'Sending email…',
  Sending: 'Sending email…',
  Sent: 'Email sent',
  Failed: 'Email failed. Check your email settings.',
  Missing: 'Email isn’t set up on this computer.',
};

@Component({
  selector: 'app-workflow-pause-action',
  imports: [Button, Icon, WorkflowDecision],
  styleUrl: './workflow-pause-action.scss',
  templateUrl: './workflow-pause-action.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkflowPauseAction {
  private readonly http = inject(HttpClient);
  readonly runId = input.required<string>();
  readonly pause = input.required<WorkflowPause>();
  readonly instructions = input.required<string>();
  /** What this pause asks besides Continue (L2-286). */
  readonly decision = input<Decision>();
  readonly backTitle = input('');
  readonly changed = output<void>();
  readonly settings = output<void>();
  protected readonly heading = computed(() => 'pause-' + this.pause().cardId);
  protected readonly message = computed(() => emailStatus[this.pause().email]);
  protected readonly canRetry = computed(() => ['Missing', 'Failed'].includes(this.pause().email));
  protected readonly pending = signal<'continue' | 'retry-email' | undefined>(undefined);
  protected readonly error = signal('');

  protected async act(action: 'continue' | 'retry-email'): Promise<void> {
    if (this.pending()) return;
    this.pending.set(action);
    this.error.set('');
    const path = '/api/workflows/' + this.runId() + '/pauses/' + this.pause().cardId + '/' + action;
    try {
      await firstValueFrom(this.http.post(path, null));
      this.changed.emit();
    } catch (e) {
      this.error.set(
        action === 'continue'
          ? 'Couldn’t continue the workflow. Try again.'
          : 'Couldn’t retry the email. Try again.',
      );
      if (e instanceof HttpErrorResponse && [404, 409].includes(e.status)) this.changed.emit();
    } finally {
      this.pending.set(undefined);
    }
  }
}
