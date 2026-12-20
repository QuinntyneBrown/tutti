import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Button } from '../button/button';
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
  /** The owner asked for it with Send callback again: one more, not counted "n of max" (L2-074). */
  readonly manual?: boolean;
}

export interface CallbackView {
  readonly url: string;
  readonly state: CallbackState;
  readonly attempts: readonly CallbackAttemptView[];
  /** How many tries Tutti makes; the rows count "n of max" only when there is more than one. */
  readonly maxAttempts: number;
  /** While retrying, how long until the next try ("40 s", "2 min"); null when it is due now (L2-074 AC6). */
  readonly nextIn?: string | null;
}

const LABELS: Record<CallbackState, string> = { waiting: 'Not sent yet', sent: 'Sent', retrying: 'Retrying', failed: 'Failed' };

/**
 * The Callback section on a job's page (Magic Patterns Job Detail `CallbackSection`, L2-073, L2-074): an `h2` with
 * the state on its right (a clock before Retrying), then `POST` and the address in mono, a line while it waits or
 * retries, a danger message when it failed with Send callback again where it can be sent, a success message once it
 * was sent again, and one row per attempt with its time, result and "n of max". Without a callback, one muted
 * sentence naming the client.
 */
@Component({
  selector: 'tutti-callback-status',
  templateUrl: './callback-status.html',
  styleUrl: './callback-status.scss',
  imports: [Button, Icon, InlineMessage],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'callback-status' },
})
export class CallbackStatus {
  readonly callback = input<CallbackView | null>(null);
  /** The client that sent the job; null for a job from the Tutti app. */
  readonly client = input<string | null>(null);
  /** The heading's id, for the section's aria-labelledby. */
  readonly headingId = input('callback-status-title');
  /** This computer took the job, so it holds the secret and offers Send callback again when it failed (L2-074 AC7). */
  readonly canSendAgain = input(false);
  /** Send callback again is under way: the button and the state read "Sending…". */
  readonly sending = input(false);
  /** When the client confirmed a callback sent again, as a clock time: "Callback sent. <client> confirmed it at <time>." */
  readonly confirmedAt = input<string | null>(null);
  /** The owner selected Send callback again. */
  readonly sendAgain = output<void>();

  protected readonly label = computed(() => {
    const callback = this.callback();
    if (!callback) return null;
    return this.sending() ? 'Sending…' : LABELS[callback.state];
  });

  /** Retrying and Sending… share the warning colour (MP CallbackLabel). */
  protected readonly tone = computed(() => (this.sending() ? 'retrying' : this.callback()?.state));

  protected readonly name = computed(() => this.client() ?? 'The client');

  protected readonly next = computed(() => {
    const callback = this.callback();
    if (!callback) return '';
    return `Attempt ${callback.attempts.length + 1} of ${callback.maxAttempts} in ${callback.nextIn ?? 'a moment'}.`;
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
