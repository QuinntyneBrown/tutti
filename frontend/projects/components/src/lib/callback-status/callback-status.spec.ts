// Traces to: L2-073 AC8 (the Callback section), the design system's Callback status page
import { TestBed } from '@angular/core/testing';
import { CallbackStatus, CallbackView } from './callback-status';

const URL = 'http://invoices.local:8080/tutti/done';

async function render(callback: CallbackView | null, client: string | null = 'Invoice bot') {
  const fixture = TestBed.createComponent(CallbackStatus);
  fixture.componentRef.setInput('callback', callback);
  fixture.componentRef.setInput('client', client);
  fixture.componentRef.setInput('headingId', 'callback-title');
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const text = (selector: string) => root.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim();
  return { root, text };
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
});
