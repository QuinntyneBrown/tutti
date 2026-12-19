// Traces to: L2-037
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { NewJobDialog } from './new-job-dialog';
import { Toasts } from '../../core/toasts';
import { JobDraftStore } from '../../core/job-draft-store';

describe('NewJobDialog', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [NewJobDialog],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(JobDraftStore).reset();
  });

  function render() {
    const fixture = TestBed.createComponent(NewJobDialog);
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);
    document.body.appendChild(fixture.nativeElement);
    fixture.autoDetectChanges();
    return { fixture, el: fixture.nativeElement as HTMLElement, closed };
  }
  const q = <T extends HTMLElement>(el: HTMLElement, s: string) => el.querySelector<T>(s)!;
  const type = (input: HTMLInputElement | HTMLTextAreaElement, value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const text = (e: Element | null) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const submit = (el: HTMLElement) => q<HTMLButtonElement>(el, 'button[type="submit"]').click();

  it('opens as a modal dialog with focus on the title', () => {
    const { el } = render();
    const dialog = q(el, '[role="dialog"]');
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(text(q(el, '#new-job-title'))).toBe('New job');
    expect(document.activeElement).toBe(q(el, '#nj-title'));
  });

  // L2-037 AC2
  it('keeps an empty title from being sent and moves focus to it', async () => {
    const { el, fixture } = render();
    type(q(el, '#nj-prompt'), 'Do the thing');
    q<HTMLButtonElement>(el, '#nj-prompt').focus();
    submit(el);
    await fixture.whenStable();
    http.expectNone('/api/jobs');
    const title = q<HTMLInputElement>(el, '#nj-title');
    expect(title.getAttribute('aria-invalid')).toBe('true');
    expect(text(q(el, '#nj-title-error'))).toBe('Enter a title for the job.');
    expect(document.activeElement).toBe(title);
  });

  // L2-037 AC1
  it('shows a busy button, closes on 202 and confirms with a toast linking to the job', async () => {
    const { el, fixture, closed } = render();
    type(q(el, '#nj-title'), 'Add CSV export');
    type(q(el, '#nj-prompt'), 'Add an Export CSV button.');
    type(q(el, '#nj-repo'), 'https://github.com/acme/web.git');
    q<HTMLButtonElement>(el, '[aria-labelledby="nj-priority-label"] button:nth-child(3)').click();
    const caps = q<HTMLInputElement>(el, '#nj-caps');
    type(caps, 'tool:node');
    caps.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    submit(el);
    await fixture.whenStable();

    const button = q<HTMLButtonElement>(el, 'button[type="submit"]');
    expect(button.getAttribute('aria-busy')).toBe('true');
    expect(button.disabled).toBe(true);
    expect(text(button)).toBe('Queuing…');

    const req = http.expectOne('/api/jobs');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      kind: 'implement', title: 'Add CSV export', prompt: 'Add an Export CSV button.', priority: 'high',
      repository: { url: 'https://github.com/acme/web.git', ref: 'main' },
      requiredCapabilities: ['tool:node'], maxAttempts: 3, pushBranch: true,
    });
    req.flush({ jobId: 'j-1', status: 'Queued', deduplicated: false }, { status: 202, statusText: 'Accepted' });
    await fixture.whenStable();

    expect(closed).toHaveBeenCalled();
    const toast = TestBed.inject(Toasts).items()[0];
    expect(toast.title).toBe('Job queued');
    expect(toast.link).toEqual({ label: 'View job', jobId: 'j-1' });
    expect(TestBed.inject(JobDraftStore).dirty()).toBe(false);
  });

  it('says when the job was already queued', async () => {
    const { el, fixture } = render();
    type(q(el, '#nj-title'), 'Same');
    type(q(el, '#nj-prompt'), 'Same prompt');
    submit(el);
    await fixture.whenStable();
    http.expectOne('/api/jobs').flush({ jobId: 'j-0', status: 'Running', deduplicated: true }, { status: 202, statusText: 'Accepted' });
    expect(TestBed.inject(Toasts).items()[0].title).toBe('Already queued - showing existing job');
  });

  // L2-037 AC3
  it('shows each server error next to its field', async () => {
    const { el, fixture, closed } = render();
    type(q(el, '#nj-title'), 'Repo job');
    type(q(el, '#nj-prompt'), 'Use the repo');
    type(q(el, '#nj-repo'), 'http://example.com/x.git');
    submit(el);
    await fixture.whenStable();
    http.expectOne('/api/jobs').flush(
      { title: 'The job draft is not valid', errors: { 'repository.url': ['Use an https://, ssh:// or git@ URL.'], 'requiredCapabilities[0]': ['Too long.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();
    expect(closed).not.toHaveBeenCalled();
    expect(text(q(el, '#nj-repo-error'))).toBe('Use an https://, ssh:// or git@ URL.');
    expect(q(el, '#nj-repo').getAttribute('aria-invalid')).toBe('true');
    expect(text(q(el, '#nj-caps-error'))).toBe('Too long.');
    expect(text(q(el, '.form-summary .alert__title'))).toBe('Fix 2 things before queuing');
    expect(q<HTMLButtonElement>(el, 'button[type="submit"]').disabled).toBe(false);
  });

  it('keeps the draft when the service does not answer', async () => {
    const { el, fixture } = render();
    type(q(el, '#nj-title'), 'Kept');
    type(q(el, '#nj-prompt'), 'Kept prompt');
    submit(el);
    await fixture.whenStable();
    http.expectOne('/api/jobs').flush(null, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    expect(text(q(el, '[role="alert"] .alert__title'))).toBe("Couldn't queue the job");
    expect(q<HTMLInputElement>(el, '#nj-title').value).toBe('Kept');
  });

  it('closes on Escape and Cancel', () => {
    const { el, closed } = render();
    q(el, '[role="dialog"]').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(closed).toHaveBeenCalledTimes(1);
    q<HTMLButtonElement>(el, '.dialog__footer .btn:not(.btn--primary)').click();
    expect(closed).toHaveBeenCalledTimes(2);
  });
});
