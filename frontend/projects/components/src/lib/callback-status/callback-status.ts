import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../icon/icon';
import { InlineMessage } from '../inline-message/inline-message';

/** Where a job's callback stands (L2-073, L2-074): not sent yet, sent, waiting to try again, or given up. */
export type CallbackState = 'waiting' | 'sent' | 'retrying' | 'failed';

/** One try at the callback: its time, as shown and as an ISO date, and its result in words. */
export interface CallbackAttemptView {
  readonly at: string;
  readonly time: string;
  /** "200 OK in 184 ms", "503 Service Unavailable", "No answer after 10 s", "Not sent: …". */
  readonly result: string;
  /** A 2xx answer arrived. */
  readonly delivered: boolean;
  /** The request went out; false when Tutti refused to send it. */
  readonly sent: boolean;
}

export interface CallbackView {
  readonly url: string;
  readonly state: CallbackState;
  readonly attempts: readonly CallbackAttemptView[];
  /** How many tries Tutti makes; the rows count "n of max" only when there is more than one. */
  readonly maxAttempts: number;
}

const LABELS: Record<CallbackState, string> = { waiting: 'Not sent yet', sent: 'Sent', retrying: 'Retrying', failed: 'Failed' };

/**
 * The Callback section on a job's page (Magic Patterns Job Detail `CallbackSection`, L2-073): an `h2` with the state
 * on its right, then `POST` and the address in mono, a line while it waits, a danger message when it failed, and
 * one row per attempt with its time and result. Without a callback, one muted sentence naming the client.
 */
@Component({
  selector: 'tutti-callback-status',
  templateUrl: './callback-status.html',
  styleUrl: './callback-status.scss',
  imports: [Icon, InlineMessage],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'callback-status' },
})
export class CallbackStatus {
  readonly callback = input<CallbackView | null>(null);
  /** The client that sent the job; null for a job from the Tutti app. */
  readonly client = input<string | null>(null);
  /** The heading's id, for the section's aria-labelledby. */
  readonly headingId = input('callback-status-title');

  protected readonly label = computed(() => {
    const callback = this.callback();
    return callback ? LABELS[callback.state] : null;
  });

  protected readonly none = computed(() => {
    const client = this.client();
    return client ? `${client} didn't ask for a callback.` : 'Jobs queued in the Tutti app have no callback.';
  });

  protected readonly failure = computed(() => {
    const client = this.client() ?? 'the client';
    const sent = (this.callback()?.attempts ?? []).filter((a) => a.sent).length;
    const tried = sent === 0 ? "Tutti didn't send it" : `Tutti tried ${sent === 1 ? 'once' : `${sent} times`} and stopped`;
    return `${tried}, so ${client} hasn't heard that this job finished.`;
  });
}
