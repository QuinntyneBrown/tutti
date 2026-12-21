// Traces to: L2-037 (AC4: capability warning, issue 049; the dependency picker, issue 060), L2-032 AC3
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { ToastService } from '@tutti/components';
import { NewJobDialog } from './new-job-dialog';
import { JobDraftStore } from '../../core/job-draft-store';
import { NodeInfoStore } from '../../core/node-info';
import { PeersStore, type PeerInfo } from '../../core/peers-store';
import { JobsStore, type JobSummary } from '../../core/jobs-store';
import { signal } from '@angular/core';

const JOBS = [
  { jobId: 'd-1', title: 'Design CSV export', status: 'Succeeded' },
  { jobId: 'd-2', title: 'Spec CSV export', status: 'Running' },
  { jobId: 'd-3', title: 'Old CSV attempt', status: 'Failed' },
] as JobSummary[];

describe('NewJobDialog', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [NewJobDialog],
      providers: [
        provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
        { provide: JobsStore, useValue: { items: signal(JOBS) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(JobDraftStore).reset();
    TestBed.inject(ToastService).clear();
  });

  afterEach(() => {
    document.body.replaceChildren();
    localStorage.removeItem('tutti.manualJobTitle');
    localStorage.removeItem('tutti.manualJobKind');
    vi.unstubAllGlobals();
  });

  async function render(manual = false, expanded = false, manualKind = manual) {
    if (manualKind) localStorage.setItem('tutti.manualJobKind', 'true');
    if (manual) localStorage.setItem('tutti.manualJobTitle', 'true');
    const fixture = TestBed.createComponent(NewJobDialog);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentRef.setInput('open', true);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    if (expanded) {
      button(fixture.nativeElement, 'More options').click();
      await fixture.whenStable();
    }
    return { fixture, el: fixture.nativeElement as HTMLElement, open: () => fixture.componentInstance.open() };
  }
  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  /** The form field whose label starts with `label`. */
  const field = (el: HTMLElement, label: string) =>
    [...el.querySelectorAll<HTMLElement>('tutti-form-field')].find((f) => text(f.querySelector('.field__label')).startsWith(label))!;
  const control = <T extends HTMLElement>(el: HTMLElement, label: string) =>
    field(el, label).querySelector<T>('input, textarea, [role="radiogroup"]')!;
  const type = (input: HTMLInputElement | HTMLTextAreaElement, value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const button = (el: HTMLElement, name: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => text(b) === name || b.getAttribute('aria-label') === name)!;

  // L2-089 AC1, AC4
  it('keeps the prompt counter and validation without a subtitle or prompt caption', async () => {
    const { el, fixture } = await render();
    const dialog = el.querySelector('[role="dialog"]')!;
    expect(dialog.querySelector('.dialog__description')).toBeNull();
    expect(dialog.hasAttribute('aria-describedby')).toBe(false);
    const prompt = control(el, 'Prompt');
    expect(field(el, 'Prompt').querySelector('.field__help')).toBeNull();
    const counter = field(el, 'Prompt').querySelector('.field__counter')!;
    expect(prompt.getAttribute('aria-describedby')).toBe(counter.id);
    button(el, 'Queue job').click();
    await fixture.whenStable();
    const error = field(el, 'Prompt').querySelector('.field__error')!;
    expect(text(error)).toBe('Tell the agent what to do.');
    expect(prompt.getAttribute('aria-describedby')?.split(' ')).toContain(error.id);
  });

  // L2-037 AC5, AC8
  it('opens with only Prompt and keeps optional changes across collapse and reopen', async () => {
    const { el, fixture } = await render();
    expect(field(el, 'Kind')).toBeUndefined();
    expect(document.activeElement).toBe(control(el, 'Prompt'));
    expect(field(el, 'Title')).toBeUndefined();
    expect(button(el, 'Enter my own title')).toBeUndefined();
    const optional = ['Priority', 'Repository address', 'Branch or tag', 'Required capabilities', 'Runs after', 'Attempts'];
    for (const label of optional) expect(field(el, label)).toBeUndefined();
    expect(button(el, 'Push commits to a branch')).toBeUndefined();
    const toggle = button(el, 'More options');
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    toggle.click();
    await fixture.whenStable();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    for (const label of optional) expect(field(el, label)).toBeTruthy();
    type(control(el, 'Branch or tag'), 'release');
    toggle.click();
    await fixture.whenStable();
    expect(field(el, 'Branch or tag')).toBeUndefined();
    toggle.click();
    await fixture.whenStable();
    expect(control<HTMLInputElement>(el, 'Branch or tag').value).toBe('release');
    button(el, 'Cancel').click();
    await fixture.whenStable();
    fixture.componentRef.setInput('open', false);
    fixture.componentRef.setInput('open', true);
    await fixture.whenStable();
    expect(button(el, 'More options').getAttribute('aria-expanded')).toBe('false');
    button(el, 'More options').click();
    await fixture.whenStable();
    expect(control<HTMLInputElement>(el, 'Branch or tag').value).toBe('release');
  });

  // L2-037 AC9–10
  it.each([
    { manualTitle: true, manualKind: false, requested: ['kind'] },
    { manualTitle: false, manualKind: true, requested: ['title'] },
    { manualTitle: true, manualKind: true, requested: [] },
  ])('respects independent overrides $manualTitle / $manualKind', async ({ manualTitle, manualKind, requested }) => {
    const session = { prompt: vi.fn().mockResolvedValue('{"title":"Generated","kind":"review"}'), destroy: vi.fn() };
    const api = { availability: vi.fn().mockResolvedValue('available'), create: vi.fn().mockResolvedValue(session) };
    vi.stubGlobal('LanguageModel', api);
    const { el, fixture } = await render(manualTitle, false, manualKind);
    if (manualTitle) type(control(el, 'Title'), 'Mine');
    else expect(field(el, 'Title')).toBeUndefined();
    if (manualKind) control(el, 'Kind').querySelectorAll<HTMLButtonElement>('[role="radio"]')[1].click();
    else expect(field(el, 'Kind')).toBeUndefined();
    type(control(el, 'Prompt'), 'Look into invoice validation');
    button(el, 'Queue job').click();
    await fixture.whenStable();
    if (requested.length) {
      await vi.waitFor(() => expect(session.destroy).toHaveBeenCalledOnce());
      expect(session.prompt.mock.calls[0][1].responseConstraint.required).toEqual(requested);
    } else {
      expect(api.availability).not.toHaveBeenCalled();
      expect(api.create).not.toHaveBeenCalled();
      expect(text(el)).not.toContain('Prompt API');
    }
    const req = http.expectOne('/api/jobs');
    expect(req.request.body).toMatchObject({ title: manualTitle ? 'Mine' : 'Generated', kind: manualKind ? 'design' : 'review' });
    req.flush({ jobId: 'independent', deduplicated: false });
  });

  it('uses the ready Prompt API once and identifies it after submission', async () => {
    const session = { prompt: vi.fn().mockResolvedValue('{"title":"Export invoices","kind":"test"}'), destroy: vi.fn() };
    const api = { availability: vi.fn().mockResolvedValue('available'), create: vi.fn().mockResolvedValue(session) };
    vi.stubGlobal('LanguageModel', api);
    const { el, fixture } = await render();
    expect(api.create).not.toHaveBeenCalled();
    TestBed.inject(JobDraftStore).update({ title: 'Ignored manual title' });
    await vi.waitFor(() => expect(text(el)).toContain('Prompt API ready'));
    const prompt = 'Add a CSV export.\nKeep filters.';
    type(control(el, 'Prompt'), prompt);
    const queue = button(el, 'Queue job');
    queue.click();
    queue.click();
    await vi.waitFor(() => expect(session.destroy).toHaveBeenCalledOnce());
    await fixture.whenStable();
    expect(session.prompt).toHaveBeenCalledOnce();
    expect(session.prompt.mock.calls[0][0]).toContain(prompt);
    const req = http.expectOne('/api/jobs');
    expect(req.request.body).toMatchObject({ title: 'Export invoices', kind: 'test', prompt });
    req.flush({ jobId: 'one', deduplicated: false });
    expect(TestBed.inject(ToastService).toasts()[0].text).toBe('“Export invoices” · test · Prompt API');
  });

  it.each(['unsupported', 'failed', 'empty'])('uses a local excerpt when the API is %s', async (reason) => {
    const session = { prompt: async () => { if (reason === 'failed') throw Error(); return ' '; }, destroy: vi.fn() };
    vi.stubGlobal('LanguageModel', reason === 'unsupported' ? undefined : {
      availability: async () => 'available', create: async () => session,
    });
    const { el, fixture } = await render();
    await vi.waitFor(() => expect(text(el)).toContain(reason === 'unsupported' ? 'Prompt API unavailable' : 'Prompt API ready'));
    type(control(el, 'Prompt'), '  Fix   the login form\nKeep the labels.');
    button(el, 'Queue job').click();
    await vi.waitFor(() => expect(text(el)).toContain('Queuing…'));
    const req = http.expectOne('/api/jobs');
    expect(req.request.body).toMatchObject({ title: 'Fix the login form', kind: 'implement' });
    req.flush({ jobId: 'two', deduplicated: false });
    expect(TestBed.inject(ToastService).toasts()[0].text).toContain('Prompt excerpt');
  });

  // L2-037 AC4: a capability no online computer has is called out while the dialog is open.
  it('warns about a picked capability that no online computer has', async () => {
    TestBed.inject(NodeInfoStore).node.set({ nodeId: 'self', name: 'Here', capabilities: ['os:macos', 'agent:claude'] });
    const peer = (status: PeerInfo['status'], capabilities: string[]) => ({ nodeId: status, name: status, status, capabilities }) as PeerInfo;
    TestBed.inject(PeersStore).peers.set([peer('online', ['os:linux', 'tool:node']), peer('offline', ['label:gpu'])]);
    const { el, fixture } = await render(false, true);
    const caps = field(el, 'Required capabilities');
    const tags = caps.querySelector<HTMLInputElement>('input')!;
    for (const tag of ['os:macos', 'tool:node']) {
      type(tags, tag);
      tags.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      await fixture.whenStable();
    }
    expect(caps.querySelector('.field__warning')).toBeNull();

    type(tags, 'label:gpu');
    tags.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    await fixture.whenStable();
    expect(text(caps.querySelector('.field__warning'))).toBe('No online computer has label:gpu. The job will wait until one joins.');
  });

  // L2-037, L2-032: Runs after picks jobs by title and sends their IDs as dependsOn.
  it('picks the jobs it runs after by title and sends them as dependsOn', async () => {
    const { el, fixture } = await render(true, true);
    const deps = field(el, 'Runs after');
    expect(text(deps.querySelector('.field__help'))).toBe('The job stays blocked until these succeed.');
    const search = deps.querySelector<HTMLInputElement>('input[role="combobox"]')!;
    expect(search.placeholder).toBe('Search jobs by title');
    type(search, 'csv');
    await fixture.whenStable();
    // Failed and cancelled jobs are not offered: the new job would be cancelled at once.
    expect([...deps.querySelectorAll('[role="option"] .job-picker__option-title')].map(text)).toEqual(['Design CSV export', 'Spec CSV export']);
    search.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    await fixture.whenStable();
    expect([...deps.querySelectorAll('.job-picker__chip-label')].map(text)).toEqual(['Design CSV export']);

    type(control(el, 'Title'), 'Implement CSV export');
    type(control(el, 'Prompt'), 'Build it.');
    button(el, 'Queue job').click();
    await fixture.whenStable();
    const req = http.expectOne('/api/jobs');
    expect(req.request.body.dependsOn).toEqual(['d-1']);
    req.flush(
      { code: 'unknown-dependency', errors: { dependsOn: ['There is no job d-1.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();
    expect(text(deps.querySelector('.field__error'))).toBe('There is no job d-1.');
  });

  it('opens as a modal dialog with focus on the title', async () => {
    const { el } = await render(true);
    const dialog = el.querySelector('[role="dialog"]')!;
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(text(dialog.querySelector('.dialog__title'))).toBe('New job');
    expect(document.activeElement).toBe(control(el, 'Title'));
  });

  // L2-037 AC2
  it('keeps an empty title from being sent and moves focus to it', async () => {
    const { el, fixture } = await render(true);
    type(control(el, 'Prompt'), 'Do the thing');
    control(el, 'Prompt').focus();
    button(el, 'Queue job').click();
    await fixture.whenStable();
    http.expectNone('/api/jobs');
    const title = control(el, 'Title');
    expect(title.getAttribute('aria-invalid')).toBe('true');
    expect(text(field(el, 'Title').querySelector('.field__error'))).toBe('Enter a title for the job.');
    expect(text(el.querySelector('.inline-message--danger'))).toBe('1 field needs attention before the job can be queued.');
    expect(document.activeElement).toBe(title);
  });

  // L2-037 AC1
  it('shows a busy button, closes on 202 and confirms with a toast linking to the job', async () => {
    const { el, fixture, open } = await render(true, true);
    type(control(el, 'Title'), 'Add CSV export');
    type(control(el, 'Prompt'), 'Add an Export CSV button.');
    type(control(el, 'Repository address'), 'https://github.com/acme/web.git');
    control(el, 'Priority').querySelectorAll<HTMLButtonElement>('[role="radio"]')[2].click();
    const caps = control<HTMLInputElement>(el, 'Required capabilities');
    type(caps, 'tool:node');
    caps.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    button(el, 'Queue job').click();
    await fixture.whenStable();

    const busy = el.querySelector<HTMLButtonElement>('.dialog__footer [aria-busy="true"]')!;
    expect(busy.disabled).toBe(true);
    expect(text(busy)).toBe('Queuing…');
    expect(button(el, 'Cancel').disabled).toBe(true);

    const req = http.expectOne('/api/jobs');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      kind: 'implement', title: 'Add CSV export', prompt: 'Add an Export CSV button.', priority: 'high',
      repository: { url: 'https://github.com/acme/web.git', ref: 'main' },
      requiredCapabilities: ['tool:node'], maxAttempts: 3, pushBranch: true,
    });
    req.flush({ jobId: 'j-1', status: 'Queued', deduplicated: false }, { status: 202, statusText: 'Accepted' });
    await fixture.whenStable();

    expect(open()).toBe(false);
    const toasts = TestBed.inject(ToastService);
    const toast = toasts.toasts()[0];
    expect(toast.title).toBe('Job queued');
    expect(toast.text).toBe('“Add CSV export”');
    expect(toast.action).toBe('View job');
    expect(TestBed.inject(JobDraftStore).dirty()).toBe(false);

    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    toasts.act(toast.id);
    expect(navigate).toHaveBeenCalledWith(['/jobs', 'j-1']);
  });

  it('says when the job was already queued', async () => {
    const { el, fixture } = await render(true);
    type(control(el, 'Title'), 'Same');
    type(control(el, 'Prompt'), 'Same prompt');
    button(el, 'Queue job').click();
    await fixture.whenStable();
    http.expectOne('/api/jobs').flush({ jobId: 'j-0', status: 'Running', deduplicated: true }, { status: 202, statusText: 'Accepted' });
    expect(TestBed.inject(ToastService).toasts()[0].title).toBe('Already queued - showing existing job');
  });

  // L2-037 AC3
  it('shows each server error next to its field', async () => {
    const { el, fixture, open } = await render(true, true);
    type(control(el, 'Title'), 'Repo job');
    type(control(el, 'Prompt'), 'Use the repo');
    type(control(el, 'Repository address'), 'http://example.com/x.git');
    button(el, 'More options').click();
    await fixture.whenStable();
    expect(field(el, 'Repository address')).toBeUndefined();
    button(el, 'Queue job').click();
    await fixture.whenStable();
    http.expectOne('/api/jobs').flush(
      { title: 'The job draft is not valid', errors: { 'repository.url': ['Use an https://, ssh:// or git@ URL.'], 'requiredCapabilities[0]': ['Too long.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await fixture.whenStable();
    expect(open()).toBe(true);
    expect(text(field(el, 'Repository address').querySelector('.field__error'))).toBe('Use an https://, ssh:// or git@ URL.');
    expect(control(el, 'Repository address').getAttribute('aria-invalid')).toBe('true');
    expect(text(field(el, 'Required capabilities').querySelector('.field__error'))).toBe('Too long.');
    expect(text(el.querySelector('.inline-message--danger .inline-message__lead'))).toBe('2 fields need attention');
    expect(document.activeElement).toBe(control(el, 'Repository address'));
    expect(button(el, 'Queue job').disabled).toBe(false);
  });

  it('keeps the draft when the service does not answer', async () => {
    const { el, fixture } = await render(true);
    type(control(el, 'Title'), 'Kept');
    type(control(el, 'Prompt'), 'Kept prompt');
    button(el, 'Queue job').click();
    await fixture.whenStable();
    http.expectOne('/api/jobs').flush(null, { status: 503, statusText: 'Unavailable' });
    await fixture.whenStable();
    expect(text(el.querySelector('[role="alert"] .inline-message__lead'))).toBe("The job wasn't queued.");
    expect(control<HTMLInputElement>(el, 'Title').value).toBe('Kept');
  });

  it('keeps the draft when closed and reopened', async () => {
    const { el, fixture } = await render(true);
    type(control(el, 'Title'), 'Half-written');
    button(el, 'Cancel').click();
    await fixture.whenStable();
    expect(el.querySelector('[role="dialog"]')).toBeNull();
    fixture.componentRef.setInput('open', false);
    fixture.componentRef.setInput('open', true);
    await fixture.whenStable();
    expect(control<HTMLInputElement>(el, 'Title').value).toBe('Half-written');
  });

  it('closes on Escape and Cancel', async () => {
    const { el, fixture, open } = await render(true);
    el.querySelector('[role="dialog"]')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();
    expect(open()).toBe(false);
    fixture.componentRef.setInput('open', false);
    fixture.componentRef.setInput('open', true);
    await fixture.whenStable();
    button(el, 'Cancel').click();
    await fixture.whenStable();
    expect(open()).toBe(false);
  });
});
