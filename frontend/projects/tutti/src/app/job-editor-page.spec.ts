import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { signal } from '@angular/core';
import { ToastService } from '@tutti/components';
import { JobDraftStore } from './core/job-draft-store';
import { JobsStore } from './core/jobs-store';
import { FactoryStore } from './core/factory-store';
import { MONACO_API_LOADER } from './jobs/job-monaco-editor/job-monaco-editor';
import type { JobTemplateSummary } from './jobs/job-template';
import { JobEditorPage } from './jobs/job-editor-page/job-editor-page';

const SUMMARIES: JobTemplateSummary[] = [
  { id: 'tpl-1', title: 'Release notes', parameterCount: 1, revision: 1, modelTier: 'frontier', localOnly: false },
  { id: 'tpl-2', title: 'Audit auth', parameterCount: 0, revision: 2, modelTier: 'fast', localOnly: true },
];

const TEMPLATE_1 = {
  id: 'tpl-1',
  revision: 1,
  definition: {
    title: 'Release notes',
    prompt: 'Write release notes for {{service}}.',
    priority: 'normal',
    maxAttempts: 3,
    pushBranch: false,
    modelTier: 'frontier',
    parameters: [{ name: 'service', defaultValue: 'billing' }],
  },
};

describe('JobEditorPage', () => {
  let http: HttpTestingController;
  let paramMap$: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let queryParamMap$: BehaviorSubject<ReturnType<typeof convertToParamMap>>;

  beforeEach(() => {
    localStorage.setItem('tutti.manualJobTitle', 'true');
    paramMap$ = new BehaviorSubject(convertToParamMap({}));
    queryParamMap$ = new BehaviorSubject(convertToParamMap({}));
    TestBed.configureTestingModule({
      imports: [JobEditorPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: paramMap$.asObservable(),
            queryParamMap: queryParamMap$.asObservable(),
            get snapshot() {
              return { paramMap: paramMap$.value, queryParamMap: queryParamMap$.value };
            },
          },
        },
        { provide: MONACO_API_LOADER, useValue: () => Promise.reject(new Error('jsdom')) },
        { provide: JobsStore, useValue: { items: signal([]) } },
        { provide: FactoryStore, useValue: { factory: signal({ name: 'Studio' }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(JobDraftStore).reset();
    TestBed.inject(ToastService).clear();
  });

  afterEach(() => {
    localStorage.removeItem('tutti.manualJobTitle');
    http.verify();
  });

  it('deep-links to a template and restores filters from URL query params', async () => {
    paramMap$.next(convertToParamMap({ templateId: 'tpl-1' }));
    queryParamMap$.next(convertToParamMap({ q: 'release', params: 'parameterized', tier: 'frontier' }));
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();

    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    http.expectOne('/api/jobs/templates/tpl-1').flush(TEMPLATE_1);
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Release notes');
    const search = fixture.nativeElement.querySelector('input[type="search"]') as HTMLInputElement;
    expect(search.value).toBe('release');
    await vi.waitFor(() => {
      const ta = fixture.nativeElement.querySelector('textarea') as HTMLTextAreaElement | null;
      expect(ta?.value).toBe('Write release notes for {{service}}.');
    });
  });

  it('shows a Template not found recovery state on 404 deep link', async () => {
    paramMap$.next(convertToParamMap({ templateId: 'missing' }));
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();

    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    http.expectOne('/api/jobs/templates/missing').flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Template not found');
  });

  it('toggles between Prompt and JSON modes and catches invalid JSON edits', async () => {
    paramMap$.next(convertToParamMap({ templateId: 'tpl-1' }));
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    http.expectOne('/api/jobs/templates/tpl-1').flush(TEMPLATE_1);
    await fixture.whenStable();

    // L2-312 AC5: a saved tier needs no setup warning.
    expect(fixture.nativeElement.textContent).not.toMatch(/provider configured|supports the Frontier tier/);
    const jsonBtn = [...fixture.nativeElement.querySelectorAll('button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'JSON',
    ) as HTMLButtonElement;
    jsonBtn.click();
    await fixture.whenStable();

    await vi.waitFor(() => {
      const ta = fixture.nativeElement.querySelector('app-job-monaco-editor textarea') as HTMLTextAreaElement | null;
      expect(ta?.value).toContain('"modelTier": "frontier"');
    });

    const ta = fixture.nativeElement.querySelector('app-job-monaco-editor textarea') as HTMLTextAreaElement;
    ta.value = '{ invalid json';
    ta.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Invalid JSON');
    const revertBtn = [...fixture.nativeElement.querySelectorAll('button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'Revert JSON',
    ) as HTMLButtonElement;
    expect(revertBtn).toBeTruthy();
    revertBtn.click();
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).not.toContain('Invalid JSON');
  });

  it('preserves unsaved JobDraftStore edits when opened at /jobs/editor', async () => {
    TestBed.inject(JobDraftStore).update({ title: 'Carried draft', prompt: 'From dialog' });
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    await fixture.whenStable();

    await vi.waitFor(() => {
      const ta = fixture.nativeElement.querySelector('app-job-monaco-editor textarea') as HTMLTextAreaElement | null;
      expect(ta?.value).toBe('From dialog');
    });
  });

  it('navigates when clicking a template and prompts before discarding dirty changes', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    paramMap$.next(convertToParamMap({ templateId: 'tpl-1' }));
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    http.expectOne('/api/jobs/templates/tpl-1').flush(TEMPLATE_1);
    await fixture.whenStable();

    // Dirty the draft via Prompt textarea.
    await vi.waitFor(() => {
      expect(fixture.nativeElement.querySelector('app-job-monaco-editor textarea')).not.toBeNull();
    });
    const ta = fixture.nativeElement.querySelector('app-job-monaco-editor textarea') as HTMLTextAreaElement;
    ta.value = 'Modified prompt';
    ta.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    // Trigger selection of tpl-2.
    fixture.componentInstance.requestSelectTemplate(SUMMARIES[1]);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('Discard unsaved changes?');
    expect(navigate).not.toHaveBeenCalledWith(['/jobs/editor', 'tpl-2'], expect.anything());

    const discard = [...document.querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === 'Discard changes',
    ) as HTMLButtonElement;
    discard.click();
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/jobs/editor', 'tpl-2'], { queryParamsHandling: 'preserve' });
  });

  it('saves a new template, refreshes the list, and deep-links to its saved ID', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    TestBed.inject(JobDraftStore).update({ title: 'Fresh template', prompt: 'Run checks.' });
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    await fixture.whenStable();

    const saveBtn = [...fixture.nativeElement.querySelectorAll('button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'Save as template',
    ) as HTMLButtonElement;
    saveBtn.click();
    await fixture.whenStable();

    const postReq = http.expectOne((r) => r.method === 'POST' && r.url === '/api/jobs/templates');
    const savedId = postReq.request.body.id;
    postReq.flush({ id: savedId, revision: 1, definition: postReq.request.body.definition });
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush([
      ...SUMMARIES,
      { id: savedId, title: 'Fresh template', parameterCount: 0, revision: 1 },
    ]);
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/jobs/editor', savedId], {
      queryParamsHandling: 'preserve',
      replaceUrl: true,
    });
  });

  it('shows a conflict alert and refreshes templates on 409 during update', async () => {
    paramMap$.next(convertToParamMap({ templateId: 'tpl-1' }));
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    http.expectOne('/api/jobs/templates/tpl-1').flush(TEMPLATE_1);
    await fixture.whenStable();

    const updateBtn = [...fixture.nativeElement.querySelectorAll('button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'Update template',
    ) as HTMLButtonElement;
    updateBtn.click();
    await fixture.whenStable();

    const postReq = http.expectOne((r) => r.method === 'POST' && r.url === '/api/jobs/templates');
    postReq.flush({ title: 'Conflict' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('This template changed elsewhere.');
  });

  it('deletes a template with inline confirmation and navigates back to /jobs/editor', async () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    paramMap$.next(convertToParamMap({ templateId: 'tpl-1' }));
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    http.expectOne('/api/jobs/templates/tpl-1').flush(TEMPLATE_1);
    await fixture.whenStable();

    const delBtn = [...fixture.nativeElement.querySelectorAll('button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'Delete',
    ) as HTMLButtonElement;
    delBtn.click();
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('Delete “Release notes”?');

    const confirmBtn = [...fixture.nativeElement.querySelectorAll('button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'Delete template',
    ) as HTMLButtonElement;
    confirmBtn.click();
    await fixture.whenStable();

    const delReq = http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/jobs/templates/tpl-1');
    expect(delReq.request.params.get('revision')).toBe('1');
    delReq.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(navigate).toHaveBeenCalledWith(['/jobs/editor'], {
      queryParamsHandling: 'preserve',
      replaceUrl: true,
    });
  });

  it('queues a plain job directly via POST /api/jobs', async () => {
    TestBed.inject(JobDraftStore).update({ title: 'Plain job', prompt: 'Do work now.' });
    const fixture = TestBed.createComponent(JobEditorPage);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates').flush(SUMMARIES);
    await fixture.whenStable();

    const queueBtn = [...fixture.nativeElement.querySelectorAll('button')].find(
      (b: HTMLButtonElement) => b.textContent?.trim() === 'Queue job',
    ) as HTMLButtonElement;
    queueBtn.click();
    await fixture.whenStable();

    const req = http.expectOne('/api/jobs');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toMatchObject({ title: 'Plain job', prompt: 'Do work now.' });
    req.flush({ jobId: 'j-99', status: 'Queued', deduplicated: false }, { status: 202, statusText: 'Accepted' });
    await fixture.whenStable();
    expect(TestBed.inject(ToastService).toasts()[0]?.title).toBe('Job queued');
  });
});
