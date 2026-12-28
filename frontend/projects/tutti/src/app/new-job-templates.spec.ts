// Traces to: L2-316, L2-094, L2-259, L2-100
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { ToastService } from '@tutti/components';
import { JobDraftStore } from './core/job-draft-store';
import { JobsStore } from './core/jobs-store';
import { NodeInfoStore, type NodeInfo } from './core/node-info';
import { PeersStore, type PeerInfo } from './core/peers-store';
import { NewJobDialog } from './jobs/new-job-dialog/new-job-dialog';

describe('NewJobDialog templated jobs (L2-316)', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [NewJobDialog],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: JobsStore, useValue: { items: signal([]) } },
        { provide: NodeInfoStore, useValue: { node: signal<NodeInfo | null>({ nodeId: 'n-self', name: 'This Mac', capabilities: [] } as NodeInfo) } },
        { provide: PeersStore, useValue: { peers: signal<PeerInfo[]>([]) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(JobDraftStore).reset();
    TestBed.inject(ToastService).clear();
  });

  afterEach(() => {
    document.body.replaceChildren();
    localStorage.removeItem('tutti.manualJobTitle');
  });

  async function render() {
    const fixture = TestBed.createComponent(NewJobDialog);
    document.body.appendChild(fixture.nativeElement);
    fixture.componentRef.setInput('open', true);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const button = (el: HTMLElement, name: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find(
      (b) => text(b) === name || b.getAttribute('aria-label') === name,
    );
  const type = (input: HTMLInputElement | HTMLTextAreaElement, value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  it('keeps 1-click submit when there are no parameters and shows collapsed Job parameters', async () => {
    const { el, fixture } = await render();
    const summary = el.querySelector('details.workflow-params > summary');
    expect(text(summary)).toBe('Job parameters');
    expect((summary?.parentElement as HTMLDetailsElement | null)?.open).toBe(false);

    const prompt = el.querySelector('textarea')!;
    type(prompt, 'Simple job');
    await fixture.whenStable();
    button(el, 'Queue job')!.click();
    await fixture.whenStable();
    const req = http.expectOne('/api/jobs');
    expect(req.request.body.prompt).toBe('Simple job');
    req.flush({ jobId: 'j-1', status: 'Queued', deduplicated: false });
  });

  it('adds parameters, inserts token chips, saves template, updates on revision and handles 409', async () => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    const { el, fixture } = await render();
    const titleInput = el.querySelector<HTMLInputElement>('tutti-text-field input')!;
    type(titleInput, 'Release notes');
    const prompt = el.querySelector<HTMLTextAreaElement>('textarea')!;
    type(prompt, 'Write notes for ');

    const summary = el.querySelector<HTMLElement>('details.workflow-params > summary')!;
    summary.click();
    button(el, 'Add parameter')!.click();
    await fixture.whenStable();

    const nameInput = el.querySelector<HTMLInputElement>('.workflow-params__row tutti-text-field input')!;
    type(nameInput, 'service');
    await fixture.whenStable();

    const chip = button(el, '{{service}}');
    expect(chip).toBeTruthy();
    prompt.setSelectionRange(prompt.value.length, prompt.value.length);
    chip!.click();
    await fixture.whenStable();
    expect(prompt.value).toBe('Write notes for {{service}}');

    // Save as template
    button(el, 'Save as template')!.click();
    await fixture.whenStable();
    const saveReq = http.expectOne('/api/jobs/templates');
    expect(saveReq.request.body.revision).toBe(0);
    expect(saveReq.request.body.definition.parameters).toEqual([{ name: 'service' }]);
    const savedId = saveReq.request.body.id;
    saveReq.flush({ id: savedId, revision: 1, definition: saveReq.request.body.definition });
    await Promise.resolve();
    await fixture.whenStable();
    fixture.detectChanges();

    // Update template -> 409 conflict retains edits
    button(el, 'Update template')!.click();
    await fixture.whenStable();
    const updateReq = http.expectOne('/api/jobs/templates');
    expect(updateReq.request.body.revision).toBe(1);
    updateReq.flush({ title: 'This template changed. Reopen it or save a new copy.' }, { status: 409, statusText: 'Conflict' });
    await Promise.resolve();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(el.textContent).toContain('This template changed');
  });

  it('opens Run job parameter dialog and posts resolved run to /api/jobs/templated', async () => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    const draft = TestBed.inject(JobDraftStore);
    draft.update({
      title: 'Audit',
      prompt: 'Audit {{service}} in {{region}}',
      parameters: [{ name: 'service' }, { name: 'region', defaultValue: 'us-east' }],
    });
    const { el, fixture } = await render();

    button(el, 'Queue job')!.click();
    await fixture.whenStable();

    const dialogTitle = [...document.querySelectorAll('.dialog__title')].map(text);
    expect(dialogTitle).toContain('Run job');

    const serviceInput = [...document.querySelectorAll<HTMLInputElement>('#workflow-values input')][0];
    type(serviceInput, 'billing');
    await fixture.whenStable();

    expect(document.body.textContent).toContain('Audit billing in us-east');

    const startBtn = [...document.querySelectorAll<HTMLButtonElement>('button[form="workflow-values"]')][0];
    startBtn.click();
    await fixture.whenStable();

    const req = http.expectOne('/api/jobs/templated');
    expect(req.request.body.definition.prompt).toBe('Audit {{service}} in {{region}}');
    expect(req.request.body.values).toEqual([
      { name: 'service', value: 'billing' },
      { name: 'region', value: 'us-east' },
    ]);
    req.flush({ jobId: 'j-9', status: 'Queued', deduplicated: false });
  });

  it('preserves imported title even when automatic titles are enabled', async () => {
    const draft = TestBed.inject(JobDraftStore);
    draft.update({
      title: 'Imported release check',
      prompt: 'Check release for {{env}}',
      parameters: [{ name: 'env', defaultValue: 'prod' }],
      imported: true,
    });
    const { el } = await render();
    expect(el.textContent).toContain('Uploaded draft');
    const titleInput = el.querySelector<HTMLInputElement>('tutti-text-field input');
    expect(titleInput?.value).toBe('Imported release check');
  });
});
