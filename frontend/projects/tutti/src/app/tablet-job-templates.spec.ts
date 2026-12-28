// Traces to: L2-318, L2-300
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { JobsStore, type JobSummary } from './core/jobs-store';
import type { JobTemplate, JobTemplateSummary } from './jobs/job-template';
import { TabletDraft } from './tablet/tablet-draft';
import { TabletNewJob } from './tablet/tablet-new-job/tablet-new-job';
import { TabletWork } from './tablet/tablet-work';

const TEMPLATES: JobTemplateSummary[] = [
  { id: 'jt-param', title: 'Release notes draft', parameterCount: 1, revision: 2, modelTier: 'balanced' },
  { id: 'jt-plain', title: 'Nightly dependency audit', parameterCount: 0, revision: 1 },
];

const PARAM_TEMPLATE: JobTemplate = {
  id: 'jt-param',
  revision: 2,
  definition: {
    title: 'Release notes draft',
    prompt: 'Write release notes for {{version}}',
    modelTier: 'balanced',
    priority: 'normal',
    requiredCapabilities: [],
    maxAttempts: 3,
    pushBranch: false,
    parameters: [{ name: 'version', defaultValue: '2.4' }],
  },
};

const PLAIN_TEMPLATE: JobTemplate = {
  id: 'jt-plain',
  revision: 1,
  definition: {
    title: 'Nightly dependency audit',
    prompt: 'Audit dependencies for vulnerabilities',
    priority: 'normal',
    requiredCapabilities: [],
    maxAttempts: 3,
    pushBranch: false,
  },
};

describe('TabletNewJob templates (L2-318)', () => {
  let http: HttpTestingController;
  let router: Router;
  let jobTemplates: ReturnType<typeof signal<readonly JobTemplateSummary[]>>;
  let pollCalls: number;

  beforeEach(() => {
    jobTemplates = signal<readonly JobTemplateSummary[]>(TEMPLATES);
    pollCalls = 0;
    TestBed.configureTestingModule({
      imports: [TabletNewJob],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: JobsStore, useValue: { items: signal<JobSummary[]>([]) } },
        {
          provide: TabletWork,
          useValue: {
            jobTemplates: jobTemplates.asReadonly(),
            poll: () => {
              pollCalls++;
            },
          },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);
    TestBed.inject(TabletDraft).reset();
  });

  afterEach(() => {
    http.verify();
    document.body.replaceChildren();
  });

  async function render() {
    const fixture = TestBed.createComponent(TabletNewJob);
    document.body.appendChild(fixture.nativeElement);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const text = (e: Element | null | undefined) => e?.textContent?.replace(/\s+/g, ' ').trim() ?? '';
  const flushMicrotasks = async (fixture: { whenStable(): Promise<unknown>; detectChanges(): void }) => {
    await Promise.resolve();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
  };
  const cardByTitle = (el: HTMLElement, title: string) =>
    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => text(b).includes(title))!;
  const dialog = () => document.querySelector<HTMLElement>('[role="dialog"]');
  const radio = (group: Element, label: string) =>
    [...group.querySelectorAll<HTMLButtonElement>('[role="radio"]')].find((b) => text(b) === label)!;

  it('lists saved job templates as touch cards under Templates', async () => {
    const { el } = await render();
    const heading = [...el.querySelectorAll('h2')].find((h) => text(h) === 'Templates');
    expect(heading).toBeTruthy();
    expect(cardByTitle(el, 'Release notes draft')).toBeTruthy();
    expect(text(cardByTitle(el, 'Release notes draft'))).toContain('1 parameter');
    expect(text(cardByTitle(el, 'Release notes draft'))).toContain('Balanced');
    expect(cardByTitle(el, 'Nightly dependency audit')).toBeTruthy();
    expect(text(cardByTitle(el, 'Nightly dependency audit'))).toContain('No parameters');
  });

  it('opens shared WorkflowParameterDialog with model tier override for a parameterized template and starts it', async () => {
    const { el, fixture } = await render();
    cardByTitle(el, 'Release notes draft').click();
    await fixture.whenStable();

    const getReq = http.expectOne('/api/jobs/templates/jt-param');
    expect(getReq.request.method).toBe('GET');
    getReq.flush(PARAM_TEMPLATE);
    await flushMicrotasks(fixture);

    const dlg = dialog();
    expect(dlg).toBeTruthy();
    expect(text(dlg!.querySelector('h2, [class*="heading"]'))).toContain('Run job');

    const tierGroup = dlg!.querySelector('[role="radiogroup"][aria-label="Model tier"]')!;
    expect(tierGroup).toBeTruthy();
    expect(text(tierGroup.querySelector('[aria-checked="true"]'))).toBe('Balanced');
    radio(tierGroup, 'Frontier').click();

    const input = dlg!.querySelector<HTMLInputElement>('input')!;
    input.value = '2.5';
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    const submit = [...dlg!.querySelectorAll<HTMLButtonElement>('button')].find((b) =>
      text(b).includes('Queue job'),
    )!;
    submit.click();
    await fixture.whenStable();

    const postReq = http.expectOne('/api/jobs/templated');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body.templateId).toBe('jt-param');
    expect(postReq.request.body.definition.modelTier).toBe('frontier');
    expect(postReq.request.body.values).toEqual([
      expect.objectContaining({ name: 'version', value: '2.5' }),
    ]);
    postReq.flush({ jobId: 'job-tpl-1' });
    await flushMicrotasks(fixture);

    expect(pollCalls).toBe(1);
    expect(router.navigate).toHaveBeenCalledWith(['/tablet/jobs', 'job-tpl-1']);
  });

  it('opens confirmation dialog with model tier tiles for an unparameterized template and starts it', async () => {
    const { el, fixture } = await render();
    cardByTitle(el, 'Nightly dependency audit').click();
    await fixture.whenStable();

    const getReq = http.expectOne('/api/jobs/templates/jt-plain');
    getReq.flush(PLAIN_TEMPLATE);
    await flushMicrotasks(fixture);

    const dlg = dialog();
    expect(dlg).toBeTruthy();
    expect(text(dlg!.querySelector('h2, [class*="heading"]'))).toContain('Nightly dependency audit');
    const tierGroup = dlg!.querySelector('[role="radiogroup"][aria-label="Model tier"]')!;
    radio(tierGroup, 'Fast').click();

    const startBtn = [...dlg!.querySelectorAll<HTMLButtonElement>('button')].find((b) =>
      text(b) === 'Start',
    )!;
    startBtn.click();
    await fixture.whenStable();

    const postReq = http.expectOne('/api/jobs/templated');
    expect(postReq.request.body.templateId).toBe('jt-plain');
    expect(postReq.request.body.definition.modelTier).toBe('fast');
    expect(postReq.request.body.values).toBeUndefined();
    postReq.flush({ jobId: 'job-tpl-2' });
    await flushMicrotasks(fixture);

    expect(pollCalls).toBe(1);
    expect(router.navigate).toHaveBeenCalledWith(['/tablet/jobs', 'job-tpl-2']);
  });

  it('shows inline error messages on fetch failure and start failure without leaving the page', async () => {
    const { el, fixture } = await render();

    cardByTitle(el, 'Nightly dependency audit').click();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates/jt-plain').flush('boom', { status: 500, statusText: 'Server Error' });
    await flushMicrotasks(fixture);
    expect(text(el)).toContain('Nightly dependency audit');
    expect(text(el)).toContain('Couldn’t open');
    expect(router.navigate).not.toHaveBeenCalled();

    cardByTitle(el, 'Nightly dependency audit').click();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templates/jt-plain').flush(PLAIN_TEMPLATE);
    await flushMicrotasks(fixture);

    const dlg = dialog()!;
    const startBtn = [...dlg.querySelectorAll<HTMLButtonElement>('button')].find((b) => text(b) === 'Start')!;
    startBtn.click();
    await fixture.whenStable();
    http.expectOne('/api/jobs/templated').flush(
      { title: 'Template rejected' },
      { status: 400, statusText: 'Bad Request' },
    );
    await flushMicrotasks(fixture);

    expect(text(dlg)).toContain('Template rejected');
    expect(router.navigate).not.toHaveBeenCalled();
  });
});
