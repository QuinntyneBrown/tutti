// Traces to: L2-073 AC8 (the Callback section), L2-074 AC2, AC6, AC7 (retries and Send callback again), the design system's Callback status page
import { TestBed } from '@angular/core/testing';
import { CallbackStatus, CallbackView } from './callback-status';

const URL = 'http://invoices.local:8080/tutti/done';

async function render(callback: CallbackView | null, client: string | null = 'Invoice bot', inputs: Record<string, unknown> = {}) {
  const fixture = TestBed.createComponent(CallbackStatus);
  fixture.componentRef.setInput('callback', callback);
  fixture.componentRef.setInput('client', client);
  fixture.componentRef.setInput('headingId', 'callback-title');
  for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const text = (selector: string) => root.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
  return { root, text, fixture };
}

const attempt = (result: string, delivered: boolean, sent = true) => ({
  at: '2026-12-20T13:58:12Z',
  time: '13:58:12',
  result,
  delivered,
  sent,
});

describe('CallbackStatus', () => {
  it('is a section labelled by its Callback heading', async () => {
    const { root } = await render(null);
    expect(root.querySelector('section')!.getAttribute('aria-labelledby')).toBe('callback-title');
    expect(root.querySelector('h2#callback-title')?.textContent).toBe('Callback');
  });

  it("names the client that didn't ask for one, with no state", async () => {
    const { root, text } = await render(null, 'release-script');
    expect(text('.callback-status__text')).toBe("release-script didn't ask for a callback.");
    expect(root.querySelector('.callback-status__state')).toBeNull();
    expect(root.querySelector('.callback-status__url')).toBeNull();
  });

  it("says the app's own jobs have no callback", async () => {
    const { text } = await render(null, null);
    expect(text('.callback-status__text')).toBe('Jobs queued in the Tutti app have no callback.');
  });

  it('shows the address and Not sent yet while the job runs', async () => {
    const { root, text } = await render({ url: URL, state: 'waiting', attempts: [], maxAttempts: 1 });
    expect(text('.callback-status__state')).toBe('Not sent yet');
    expect(root.querySelector('.callback-status__state--waiting')).not.toBeNull();
    expect(text('.callback-status__url')).toBe(`POST ${URL}`);
    expect(text('.callback-status__text')).toBe('Sent when the job finishes.');
    expect(root.querySelector('.callback-status__attempts')).toBeNull();
  });

  it('reads Sent with the attempt time and result once delivered (AC8)', async () => {
    const { root, text } = await render({ url: URL, state: 'sent', attempts: [attempt('200 OK in 184 ms', true)], maxAttempts: 1 });
    expect(text('.callback-status__state')).toBe('Sent');
    expect(root.querySelector('.callback-status__state--sent')).not.toBeNull();
    const list = root.querySelector('ol.callback-status__attempts')!;
    expect(list.getAttribute('aria-label')).toBe('Callback attempts');
    const time = list.querySelector('time')!;
    expect(time.textContent).toBe('13:58:12');
    expect(time.getAttribute('datetime')).toBe('2026-12-20T13:58:12Z');
    expect(text('.callback-status__result')).toBe('200 OK in 184 ms');
    expect(list.querySelector('.callback-status__icon--ok')).not.toBeNull();
    expect(root.querySelector('.callback-status__count')).toBeNull();
    expect(root.querySelector('tutti-inline-message')).toBeNull();
  });

  it('says the client has not heard when the one attempt failed', async () => {
    const { root, text } = await render({ url: URL, state: 'failed', attempts: [attempt('No answer after 10 s', false)], maxAttempts: 1 });
    expect(text('.callback-status__state')).toBe('Failed');
    const message = root.querySelector('tutti-inline-message')!;
    expect(message.classList).toContain('inline-message--danger');
    expect(message.classList).toContain('callback-status__message');
    expect(message.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      "Callback failed. Tutti tried once and stopped, so Invoice bot hasn't heard that this job finished.",
    );
    expect(root.querySelector('.callback-status__icon--failed')).not.toBeNull();
  });

  it('counts the attempts sent when there were several', async () => {
    const attempts = [attempt('502 Bad Gateway', false), attempt('Connection refused', false)];
    const { root } = await render({ url: URL, state: 'failed', attempts, maxAttempts: 5 });
    expect(root.querySelector('tutti-inline-message')?.textContent).toContain('Tutti tried 2 times and stopped');
    expect([...root.querySelectorAll('.callback-status__count')].map((c) => c.textContent?.trim())).toEqual(['1 of 5', '2 of 5']);
  });

  it("says Tutti didn't send it when nothing went out", async () => {
    const { root } = await render({
      url: URL,
      state: 'failed',
      attempts: [attempt("Not sent: the client's token was revoked", false, false)],
      maxAttempts: 1,
    });
    expect(root.querySelector('tutti-inline-message')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
      "Callback failed. Tutti didn't send it, so Invoice bot hasn't heard that this job finished.",
    );
  });

  it('marks Retrying in the warning colour', async () => {
    const { root, text } = await render({ url: URL, state: 'retrying', attempts: [attempt('503 Service Unavailable', false)], maxAttempts: 5 });
    expect(text('.callback-status__state')).toBe('Retrying');
    expect(root.querySelector('.callback-status__state--retrying')).not.toBeNull();
  });

  // L2-074 AC6 (MP CallbackLabel): a clock before Retrying, and which attempt comes next, and when.
  it('says the client has not confirmed yet, and when the next attempt is due', async () => {
    const tries = [attempt('503 Service Unavailable', false), attempt('No answer after 10 s', false)];
    const { root, text } = await render({ url: URL, state: 'retrying', attempts: tries, maxAttempts: 5, nextIn: '40 s' }, 'nightly-build');
    expect(root.querySelector('.callback-status__state tutti-icon')?.getAttribute('data-icon')).toBe('clock');
    expect(text('.callback-status__text--after')).toBe("nightly-build hasn't confirmed yet. Attempt 3 of 5 in 40 s.");
    expect([...root.querySelectorAll('.callback-status__count')].map((c) => c.textContent?.trim())).toEqual(['1 of 5', '2 of 5']);
    expect(root.querySelector('tutti-inline-message')).toBeNull();
  });

  it('says the next attempt is coming when it is due', async () => {
    const { text } = await render({ url: URL, state: 'retrying', attempts: [attempt('503 Service Unavailable', false)], maxAttempts: 5, nextIn: null });
    expect(text('.callback-status__text--after')).toBe("Invoice bot hasn't confirmed yet. Attempt 2 of 5 in a moment.");
  });

  // L2-074 AC2.
  it('says Tutti tried 5 times and stopped', async () => {
    const tries = Array.from({ length: 5 }, () => attempt('500 Internal Server Error', false));
    const { text } = await render({ url: URL, state: 'failed', attempts: tries, maxAttempts: 5 });
    expect(text('tutti-inline-message')).toBe("Callback failed. Tutti tried 5 times and stopped, so Invoice bot hasn't heard that this job finished.");
  });

  // L2-074 AC7: only where the secret is, so only on the computer that took the job.
  it('offers Send callback again only where it can be sent', async () => {
    const failed: CallbackView = { url: URL, state: 'failed', attempts: [attempt('410 Gone', false)], maxAttempts: 5 };
    expect((await render(failed)).root.querySelector('[tutti-button]')).toBeNull();

    const { root, fixture } = await render(failed, 'Invoice bot', { canSendAgain: true });
    const button = root.querySelector<HTMLButtonElement>('.callback-status__action button')!;
    expect(button.textContent?.trim()).toBe('Send callback again');
    expect(root.querySelector('.callback-status__action tutti-icon')?.getAttribute('data-icon')).toBe('refresh-cw');
    let asked = 0;
    fixture.componentInstance.sendAgain.subscribe(() => asked++);
    button.click();
    expect(asked).toBe(1);
  });

  it('reads Sending… on the button and the state while it sends', async () => {
    const failed: CallbackView = { url: URL, state: 'failed', attempts: [attempt('410 Gone', false)], maxAttempts: 5 };
    const { root, text } = await render(failed, 'Invoice bot', { canSendAgain: true, sending: true });
    const button = root.querySelector<HTMLButtonElement>('.callback-status__action button')!;
    expect(button.textContent?.trim()).toBe('Sending…');
    expect(button.getAttribute('aria-busy')).toBe('true');
    expect(text('.callback-status__state')).toBe('Sending…');
    expect(root.querySelector('.callback-status__state--retrying')).not.toBeNull();
  });

  it('says the client confirmed it, at the time, once it was sent again; that try is not counted', async () => {
    const tries = [
      ...Array.from({ length: 5 }, () => attempt('502 Bad Gateway', false)),
      { ...attempt('200 OK in 211 ms', true), time: '14:20:03', manual: true },
    ];
    const { root, text } = await render({ url: URL, state: 'sent', attempts: tries, maxAttempts: 5 }, 'Invoice bot', { confirmedAt: '14:20:03' });
    expect(text('tutti-inline-message')).toBe('Callback sent. Invoice bot confirmed it at 14:20:03.');
    expect(root.querySelector('tutti-inline-message')!.getAttribute('tone')).toBe('success');
    expect(root.querySelector('[tutti-button]')).toBeNull();
    const rows = [...root.querySelectorAll('.callback-status__attempt')];
    expect(rows).toHaveLength(6);
    expect(rows[5].querySelector('.callback-status__count')).toBeNull();
    expect(rows[4].querySelector('.callback-status__count')?.textContent?.trim()).toBe('5 of 5');
  });
});
